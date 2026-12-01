using System.Diagnostics;
using System.Globalization;
using AutoSwitch.App.Win32;
using AutoSwitch.Core;
using W = AutoSwitch.App.Win32.Win32;

namespace AutoSwitch.App;

/// <summary>
/// トレイ常駐の本体（WinForms の ApplicationContext を使っていた TrayApplicationContext の代わり）。UI スレッドで動き、監視は MonitorRunner のスレッドが回す。
/// 状態変更は監視スレッドから届くので、見えない窓（MessageWindow）経由で UI スレッドへ渡す。
/// 後片付けは Dispose に集める（購読の解除 → 設定画面を閉じる → タスクバーの残量表示の破棄 → 監視の停止 → アイコンとメニューの解放の順）。
/// </summary>
internal sealed class TrayApplication : IDisposable
{
    // メニューの項目の番号（0 は「選ばれなかった」）
    private const int MenuSettings = 1;
    private const int MenuOpenConfig = 2;
    private const int MenuOpenLogs = 3;
    private const int MenuAutoStart = 4;
    private const int MenuVersion = 5;
    private const int MenuExit = 6;

    private readonly TrayIcons _icons;
    private readonly MessageWindow _window;
    private readonly NotifyIcon _notifyIcon;
    private readonly AutoSwitchEngine _engine;
    private MonitorRunner? _runner;
    private readonly IAppLogger _logger;
    private readonly AutoStartRegistration _autoStart;

    // 最後に読んだ自動起動の登録状態。読めなかったときは null（メニューの項目を選べなくする）
    private bool? _autoStartChecked;

    // 同時に1つだけ開く設定画面（Issue rurute/inzone-auto-switch#9）。閉じたら null に戻す
    private SettingsWindow? _settingsWindow;

    // タスクバーの残量表示（Issue rurute/inzone-auto-switch#27）。作れなかったときは null のまま常駐を続ける
    private TaskbarBatteryOverlay? _overlay;

    private bool _stopped;

    public TrayApplication(
        AutoSwitchEngine engine,
        AppSettings settings,
        IAppLogger logger,
        TrayIcons icons,
        AutoStartRegistration autoStart,
        IBudsTransport transport)
    {
        _engine = engine;
        _logger = logger;
        _autoStart = autoStart;

        // icons の所有権はここで受け取る。構築に失敗したら、受け取った分ごと捨てて投げ直す
        _icons = icons;

        try
        {
            // UI スレッドで見えない窓を作る。Post の行き先と、トレイの知らせの受け口になる
            _window = new MessageWindow();
            _notifyIcon = new NotifyIcon(_window);
            _window.TrayCallback += OnTrayCallback;
            _window.TaskbarCreated += OnTaskbarCreated;

            SyncAutoStartCheck();

            _notifyIcon.SetIcon(_icons.For(engine.State));
            _notifyIcon.SetTip(TooltipFor(engine.State));
            _notifyIcon.Show();

            _engine.StateChanged += OnStateChanged;

            // 作れなくても TryCreate が記録して null を返す。構築の失敗（catch → Release → 再送出）にはしない
            _overlay = TaskbarBatteryOverlay.TryCreate(logger, settings.ShowTaskbarBattery);
            _engine.LevelsUpdated += OnLevelsUpdated;

            _runner = new MonitorRunner(engine, settings, logger, transport);
            _runner.Start();

            // 再生デバイスが未設定なら、メッセージループが回ってから設定画面を 1 回だけ開く（閉じても開き直さない）
            if (!settings.PlaybackTargetsConfigured)
            {
                _window.Post(OpenSettings);
            }
        }
        catch
        {
            Release();
            throw;
        }
    }

    /// <summary>監視スレッドの終了を確認できたか。Dispose のあとに読む</summary>
    public bool MonitorStoppedCleanly => _runner?.StoppedCleanly ?? false;

    internal static string TooltipFor(HeadsetState state) => state switch
    {
        HeadsetState.Connected => Strings.Tray_TooltipConnected,
        HeadsetState.Disconnected => Strings.Tray_TooltipDisconnected,
        _ => Strings.Tray_TooltipUnknown,
    };

    private void OnStateChanged(object? sender, HeadsetState state)
    {
        try
        {
            if (_stopped)
            {
                return;
            }

            _window.Post(() => Apply(state));
        }
        catch (Exception ex)
        {
            // 表示の更新に失敗しても監視は続ける
            _logger.Write(LogLevel.Warn, string.Format(CultureInfo.CurrentCulture, Strings.Tray_StatusUpdateFailed, ex.Message));
        }
    }

    // 監視スレッドから届く。表示の失敗は監視スレッドへ投げ返さず、UI スレッドの未処理例外にもしない
    private void OnLevelsUpdated(BudsLevels? levels)
    {
        try
        {
            if (_stopped)
            {
                return;
            }

            _window.Post(() =>
            {
                try
                {
                    if (_stopped)
                    {
                        return;
                    }

                    _overlay?.SetLevels(levels);
                }
                catch (Exception ex)
                {
                    _logger.Write(LogLevel.Warn, string.Format(CultureInfo.CurrentCulture, Strings.Tray_OverlayUpdateFailed, ex.Message));
                }
            });
        }
        catch (Exception ex)
        {
            _logger.Write(LogLevel.Warn, string.Format(CultureInfo.CurrentCulture, Strings.Tray_OverlayUpdateFailed, ex.Message));
        }
    }

    private void Apply(HeadsetState state)
    {
        if (_stopped)
        {
            return;
        }

        _notifyIcon.SetIcon(_icons.For(state));
        _notifyIcon.SetTip(TooltipFor(state));
    }

    private void OnTaskbarCreated()
    {
        if (!_stopped)
        {
            _notifyIcon.Show();
        }
    }

    // NOTIFYICON_VERSION_4: lParam の下位がイベント
    private void OnTrayCallback(nint wParam, nint lParam)
    {
        if (_stopped)
        {
            return;
        }

        switch ((uint)W.LowWord(lParam))
        {
            case W.WM_CONTEXTMENU:
                ShowMenu();
                break;

            case W.WM_LBUTTONDBLCLK:
                OpenSettings();
                break;
        }
    }

    /// <summary>
    /// メニューを出し、選ばれた項目を実行する。項目と順番は WinForms 版と同じ。
    /// レジストリは regedit など外からも変えられるので、出すたびに自動起動の登録を読み直す
    /// </summary>
    private void ShowMenu()
    {
        SyncAutoStartCheck();

        var menu = W.CreatePopupMenu();
        if (menu == 0)
        {
            return;
        }

        int command;
        try
        {
            W.AppendMenuW(menu, W.MF_STRING, MenuSettings, Strings.Tray_MenuSettings);
            W.AppendMenuW(menu, W.MF_STRING, MenuOpenConfig, Strings.Tray_MenuOpenConfig);
            W.AppendMenuW(menu, W.MF_STRING, MenuOpenLogs, Strings.Tray_MenuOpenLogs);
            if (_autoStartChecked is { } enabled)
            {
                W.AppendMenuW(menu, W.MF_STRING | (enabled ? W.MF_CHECKED : 0), MenuAutoStart, Strings.Tray_MenuAutoStart);
            }
            else
            {
                // 読めないことを OFF として見せない（spec §4）。選べなくして文言で知らせる
                W.AppendMenuW(menu, W.MF_STRING | W.MF_GRAYED, MenuAutoStart, string.Format(CultureInfo.CurrentCulture, Strings.Tray_MenuAutoStartUnreadable, Strings.Tray_MenuAutoStart));
            }

            W.AppendMenuW(menu, W.MF_SEPARATOR, 0, null);
            // 不具合の報告でどの版かを伝えられるように、番号だけを押せない項目で出す（コミットの印はログにだけ出す）
            W.AppendMenuW(menu, W.MF_STRING | W.MF_GRAYED, MenuVersion, $"AutoSwitch for INZONE {AppVersion.ForDisplay(AppVersion.Current)}");
            W.AppendMenuW(menu, W.MF_STRING, MenuExit, Strings.Tray_MenuExit);

            W.GetCursorPos(out var point);
            // 前面に出しておかないと、メニューの外をクリックしても閉じない。出したあとの WM_NULL も同じ理由
            W.SetForegroundWindow(_window.Handle);
            command = W.TrackPopupMenuEx(menu, W.TPM_RETURNCMD | W.TPM_NONOTIFY | W.TPM_RIGHTBUTTON, point.X, point.Y, _window.Handle, 0);
            W.PostMessageW(_window.Handle, W.WM_NULL, 0, 0);
        }
        finally
        {
            W.DestroyMenu(menu);
        }

        switch (command)
        {
            case MenuSettings:
                OpenSettings();
                break;
            case MenuOpenConfig:
                Open(AppPaths.ConfigPath, Strings.Tray_ItemConfigFile);
                break;
            case MenuOpenLogs:
                Open(AppPaths.LogFolder, Strings.Tray_ItemLogFolder);
                break;
            case MenuAutoStart:
                ToggleAutoStart();
                break;
            case MenuExit:
                ExitApplication();
                break;
        }
    }

    /// <summary>
    /// Run キーの実際の登録状態を読む。読み取れなかったときは null にし、メニューの項目を選べなくする（spec §4）
    /// </summary>
    private void SyncAutoStartCheck()
    {
        try
        {
            _autoStartChecked = _autoStart.IsEnabled();
        }
        catch (Exception ex)
        {
            _autoStartChecked = null;
            _logger.Write(LogLevel.Warn, string.Format(CultureInfo.CurrentCulture, Strings.Tray_AutoStartStateUnreadable, ex.Message));
        }
    }

    /// <summary>
    /// メニューの選択で ON/OFF を切り替える。成否にかかわらず最後に実際の登録状態を読み直すので、
    /// 失敗したときに成功した表示は残らない（spec §4）。ダイアログは出さない
    /// </summary>
    private void ToggleAutoStart()
    {
        if (_autoStartChecked is not { } current)
        {
            return;
        }

        var enable = !current;
        try
        {
            if (enable)
            {
                _autoStart.Enable();
                _logger.Write(LogLevel.Info, Strings.Tray_AutoStartEnabled);
            }
            else
            {
                _autoStart.Disable();
                _logger.Write(LogLevel.Info, Strings.Tray_AutoStartDisabled);
            }
        }
        catch (Exception ex)
        {
            _logger.Write(LogLevel.Error, string.Format(CultureInfo.CurrentCulture, enable ? Strings.Tray_AutoStartEnableFailed : Strings.Tray_AutoStartDisableFailed, ex.Message));
        }
        finally
        {
            SyncAutoStartCheck();
        }
    }

    /// <summary>
    /// 設定画面を開く。開いていれば前面に出すだけにする。開くたびに config.json とデバイスの一覧を読み直す（spec §4）
    /// </summary>
    private void OpenSettings()
    {
        if (_stopped)
        {
            return;
        }

        SettingsWindow? window = null;
        try
        {
            if (_settingsWindow is { IsAlive: true } opened)
            {
                opened.Activate();
                return;
            }

            var source = SettingsFileEditor.Open(AppPaths.ConfigPath);
            var (playback, capture, defaultPlayback) = DeviceListProvider.Load();
            var model = SettingsFormModel.Create(source.Values, playback, capture, defaultPlayback);
            var handler = new SettingsSaveHandler(
                AppPaths.ConfigPath, _engine.Settings, _logger, () => _runner?.RequestResync(), enabled => _overlay?.SetEnabled(enabled));
            window = new SettingsWindow(model, source.Problem, handler.Save);
            var created = window;
            // 後から開いた画面の参照を消さないよう、自分のときだけ null に戻す
            created.Closed += () =>
            {
                if (ReferenceEquals(_settingsWindow, created))
                {
                    _settingsWindow = null;
                }
            };
            _settingsWindow = created;
            created.Show();
        }
        catch (Exception ex)
        {
            // 設定画面を開けなくても常駐は続ける（UI スレッドの未処理例外にすると Program の致命的エラーの経路で終了してしまう）
            // 作りかけの画面の破棄で失敗しても、元の失敗の記録と表示は続ける
            try
            {
                window?.Dispose();
            }
            catch (Exception)
            {
            }

            _logger.Write(LogLevel.Error, string.Format(CultureInfo.CurrentCulture, Strings.Tray_OpenSettingsFailedLog, ex.Message));
            Dialogs.ShowWarning(0, $"{Strings.Tray_OpenSettingsFailedMessage}{Environment.NewLine}{Environment.NewLine}{ex.Message}");
        }
    }

    // ログにはパスを書かず、項目の名前（設定ファイル・ログフォルダ）で書く。ダイアログにはパスを出す
    private void Open(string path, string itemName)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _logger.Write(LogLevel.Warn, string.Format(CultureInfo.CurrentCulture, Strings.Tray_OpenItemFailedLog, itemName, AppPaths.ForLog(ex.Message)));
            Dialogs.ShowWarning(0, $"{Strings.Tray_OpenFailedMessage}{Environment.NewLine}{Environment.NewLine}{path}{Environment.NewLine}{Environment.NewLine}{ex.Message}");
        }
    }

    private void ExitApplication()
    {
        _notifyIcon.Hide();
        MessageLoop.Quit();
    }

    public void Dispose()
    {
        if (!_stopped)
        {
            Release();
        }
    }

    // 構築の失敗と通常の終了の両方から呼ぶ。作られていない資源は null なので飛ばす。
    // 購読していない状態での -= は何もしないので、そのまま呼んでよい
    private void Release()
    {
        _stopped = true;
        _engine.StateChanged -= OnStateChanged;
        _engine.LevelsUpdated -= OnLevelsUpdated;
        // 設定画面は保存せずに閉じる。監視の停止より前に行う（spec §4「終了との関係」）
        _settingsWindow?.Dispose();
        _settingsWindow = null;
        // 窓とタイマーは UI スレッドの資源なので、監視の停止より前に捨てる
        _overlay?.Dispose();
        _overlay = null;
        _runner?.Dispose();
        _notifyIcon?.Dispose();
        _window?.Dispose();
        _icons.Dispose();
    }
}
