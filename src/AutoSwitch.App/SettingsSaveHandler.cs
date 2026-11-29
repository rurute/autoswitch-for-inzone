using System.Globalization;
using AutoSwitch.Core;

namespace AutoSwitch.App;

/// <summary>
/// 設定画面の保存。config.json の7項目を書き換え、成功したら動作中の設定へ反映し、合わせ直しを頼む（spec §5・§6、英語対応 spec §3.1）。
/// 合わせ直しは監視スレッドで行う（ここでは音声を操作しない）。失敗したら理由を返し、動作中の設定は変えない
/// </summary>
internal sealed class SettingsSaveHandler
{
    private readonly string _configPath;
    private readonly LiveSettings _settings;
    private readonly IAppLogger _logger;
    private readonly Action _requestResync;
    private readonly Action<bool> _setTaskbarBattery;

    public SettingsSaveHandler(
        string configPath, LiveSettings settings, IAppLogger logger, Action requestResync, Action<bool> setTaskbarBattery)
    {
        _configPath = configPath;
        _settings = settings;
        _logger = logger;
        _requestResync = requestResync;
        _setTaskbarBattery = setTaskbarBattery;
    }

    /// <summary>保存して合わせ直しを頼む。成功で null、失敗で理由</summary>
    public string? Save(SwitchSettings values)
    {
        var result = SettingsFileEditor.Save(_configPath, values);
        if (!result.Succeeded)
        {
            var error = result.Error ?? Strings.Tray_UnknownDetail;
            // ログにはユーザー名を含むパスを残さない。画面に返す理由はパスのまま（Open と同じ扱い）
            _logger.Write(LogLevel.Warn, string.Format(CultureInfo.CurrentCulture, Strings.Tray_SaveFailedLog, AppPaths.ForLog(error)));
            return error;
        }

        // 入れ替えるのは UI スレッドだけなので、読んでから入れ替えるまでに他から変わることはない
        _settings.Replace(values.ApplyTo(_settings.Current));
        _setTaskbarBattery(values.ShowTaskbarBattery);
        _logger.Write(LogLevel.Info, values.DescribeSaved());

        // 入れ替えのあとに頼む。先に頼むと、監視スレッドが古い設定で合わせ直してしまう
        _requestResync();
        return null;
    }
}
