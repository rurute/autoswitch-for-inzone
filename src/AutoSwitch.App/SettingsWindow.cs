using System.Globalization;
using AutoSwitch.App.Win32;
using AutoSwitch.Core;
using W = AutoSwitch.App.Win32.Win32;

namespace AutoSwitch.App;

/// <summary>
/// 設定画面（Issue rurute/inzone-auto-switch#9）。Win32 の標準のコントロールで作る、モードレスの窓（WinForms の SettingsForm の代わり）。
/// SettingsFormModel を表示し、選んだ結果を保存の処理へ渡すだけにする。
/// 保存に成功したら閉じ、失敗したら理由をダイアログで出して閉じない。キャンセルと × と Esc は確認せずに閉じる（spec §4）。
/// Enter では保存しない（既定のボタンを持たない）。ただしボタンにフォーカスがあるときは、そのボタンを押す。
/// 大きさは文言の長さを測って決める（日本語と英語で変わる）。寸法は 96 dpi の値を、システムの dpi に合わせて拡大する。
/// </summary>
internal sealed class SettingsWindow : Win32Window
{
    private const string ClassName = "AutoSwitchForInzone.Settings";
    private const int SaveId = 100;
    private static readonly nint HwndBottom = 1;

    // 96 dpi のときの寸法（ピクセル）。WinForms 版の値に合わせる
    private const int BasePadding = 12;
    private const int BaseMargin = 3;
    private const int BaseNoticeBottom = 9;
    private const int BaseGroupPadding = 9;
    private const int BaseGap = 6;
    private const int BaseComboWidth = 360;
    private const int BaseNoticeExtra = 160;
    private const int BaseButtonMinWidth = 75;
    private const int BaseButtonMinHeight = 23;
    private const int BaseDropDownHeight = 240;

    // 注意書きの色（WinForms の Color.Firebrick）。COLORREF は 0x00BBGGRR
    private const uint FirebrickColorRef = 0x002222B2;

    private readonly Func<SwitchSettings, string?> _save;
    private readonly float _scale;
    private readonly List<nint> _notices = new();
    private readonly List<nint> _buttons = new();
    private nint _font;
    private nint _lastFocus;
    private nint _firstFocus;

    private readonly Combo _budsPlayback;
    private readonly Combo _budsCapture;
    private readonly Combo _speakerPlayback;
    private readonly Combo _speakerCapture;
    private readonly nint _switchOnConnect;
    private readonly nint _switchOnDisconnect;
    private readonly nint _showTaskbarBattery;

    /// <param name="fileProblem">null でなければ上部に出し、保存を押せなくする</param>
    /// <param name="save">保存と反映を行い、失敗したら理由、成功したら null を返す</param>
    public SettingsWindow(SettingsFormModel model, string? fileProblem, Func<SwitchSettings, string?> save)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(save);
        _save = save;
        _scale = Math.Max(1u, W.GetDpiForSystem()) / 96f;
        _font = CreateMessageFont();

        try
        {
            CreateWindow(
                ClassName,
                Strings.SettingsForm_Title,
                W.WS_OVERLAPPED | W.WS_CAPTION | W.WS_SYSMENU,
                W.WS_EX_DLGMODALFRAME | W.WS_EX_CONTROLPARENT | W.WS_EX_APPWINDOW,
                0, 0, 100, 100, 0,
                W.GetSysColorBrush(W.COLOR_BTNFACE));
            AppIcon.Apply(Handle);

            // 作る順番がそのまま Tab の順番になる
            var notices = model.Notices.ToList();
            if (fileProblem is not null)
            {
                notices.Insert(0, string.Format(CultureInfo.CurrentCulture, Strings.SettingsForm_FileProblemNotice, fileProblem));
            }

            foreach (var notice in notices)
            {
                _notices.Add(Child("STATIC", notice, W.SS_LEFT | W.SS_NOPREFIX));
            }

            var connectGroup = Child("BUTTON", Strings.SettingsForm_GroupConnect, W.BS_GROUPBOX);
            _switchOnConnect = Child("BUTTON", Strings.SettingsForm_SwitchOnConnect, W.BS_AUTOCHECKBOX | W.WS_TABSTOP | W.WS_GROUP);
            _budsPlayback = NewCombo(Strings.SettingsForm_ConnectPlayback, model.BudsPlayback);
            _budsCapture = NewCombo(Strings.SettingsForm_ConnectCapture, model.BudsCapture);

            var disconnectGroup = Child("BUTTON", Strings.SettingsForm_GroupDisconnect, W.BS_GROUPBOX);
            _switchOnDisconnect = Child("BUTTON", Strings.SettingsForm_SwitchOnDisconnect, W.BS_AUTOCHECKBOX | W.WS_TABSTOP | W.WS_GROUP);
            _speakerPlayback = NewCombo(Strings.SettingsForm_DisconnectPlayback, model.SpeakerPlayback);
            _speakerCapture = NewCombo(Strings.SettingsForm_DisconnectCapture, model.SpeakerCapture);

            _showTaskbarBattery = Child("BUTTON", Strings.SettingsForm_ShowTaskbarBattery, W.BS_AUTOCHECKBOX | W.WS_TABSTOP | W.WS_GROUP);

            var saveButton = Child("BUTTON", Strings.SettingsForm_Save, W.BS_PUSHBUTTON | W.WS_TABSTOP | W.WS_GROUP, SaveId);
            var cancelButton = Child("BUTTON", Strings.SettingsForm_Cancel, W.BS_PUSHBUTTON | W.WS_TABSTOP, W.IDCANCEL);
            _buttons.Add(saveButton);
            _buttons.Add(cancelButton);
            if (fileProblem is not null)
            {
                W.EnableWindow(saveButton, false);
            }

            SetCheck(_switchOnConnect, model.SwitchOnConnect);
            SetCheck(_switchOnDisconnect, model.SwitchOnDisconnect);
            SetCheck(_showTaskbarBattery, model.ShowTaskbarBattery);
            _firstFocus = _switchOnConnect;

            // 枠は中のコントロールより奥に置く（手前にあると、中のコントロールの上に枠を描き直してしまう）。
            // 枠は Tab で止まらないので、奥へ移しても Tab の順番は変わらない
            const uint SWP_NOMOVE = 0x0002, SWP_NOSIZE = 0x0001;
            W.SetWindowPos(connectGroup, HwndBottom, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | W.SWP_NOACTIVATE);
            W.SetWindowPos(disconnectGroup, HwndBottom, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | W.SWP_NOACTIVATE);

            Layout(connectGroup, disconnectGroup, saveButton, cancelButton);
        }
        catch
        {
            Dispose();
            DeleteFont();
            throw;
        }
    }

    /// <summary>閉じたとき（保存・キャンセル・×・終了のどれでも）、UI スレッドで発火する</summary>
    public event Action? Closed;

    /// <summary>出して前面に出す。キーボード操作をこの窓に向ける</summary>
    public void Show()
    {
        MessageLoop.DialogWindow = Handle;
        W.ShowWindow(Handle, W.SW_SHOW);
        Activate();
        W.SetFocus(_firstFocus);
    }

    /// <summary>前面に出す（最小化されていれば戻す）</summary>
    public void Activate()
    {
        if (W.IsIconic(Handle))
        {
            W.ShowWindow(Handle, W.SW_RESTORE);
        }

        W.SetForegroundWindow(Handle);
    }

    protected override nint WndProc(uint message, nint wParam, nint lParam)
    {
        switch (message)
        {
            case W.WM_COMMAND:
                OnCommand(W.LowWord(wParam));
                return 0;

            case W.WM_CLOSE:
                Dispose();
                return 0;

            case W.WM_CTLCOLORSTATIC:
            case W.WM_CTLCOLORBTN:
                // 背景は窓と同じ色にする。注意書きだけ赤字にする
                W.SetBkColor(wParam, W.GetSysColor(W.COLOR_BTNFACE));
                if (_notices.Contains(lParam))
                {
                    W.SetTextColor(wParam, FirebrickColorRef);
                }

                return W.GetSysColorBrush(W.COLOR_BTNFACE);

            case W.WM_ACTIVATE:
                // ダイアログと同じく、ほかの窓へ移って戻ったときにフォーカスを戻す
                if (W.LowWord(wParam) == W.WA_INACTIVE)
                {
                    var focus = W.GetFocus();
                    if (focus != 0 && W.IsChild(Handle, focus))
                    {
                        _lastFocus = focus;
                    }
                }
                else if (_lastFocus != 0)
                {
                    W.SetFocus(_lastFocus);
                    return 0;
                }

                break;

            case W.WM_DESTROY:
                if (MessageLoop.DialogWindow == Handle)
                {
                    MessageLoop.DialogWindow = 0;
                }

                break;
        }

        return base.WndProc(message, wParam, lParam);
    }

    protected override void OnDestroyed()
    {
        DeleteFont();
        var closed = Closed;
        Closed = null;
        closed?.Invoke();
    }

    private void DeleteFont()
    {
        if (_font != 0)
        {
            W.DeleteObject(_font);
            _font = 0;
        }
    }

    private void OnCommand(int id)
    {
        switch (id)
        {
            case SaveId:
                Save();
                break;

            case W.IDCANCEL:
                Dispose();
                break;

            case W.IDOK:
                // Enter。ボタンにフォーカスがあるときだけ、そのボタンを押す
                var focus = W.GetFocus();
                if (_buttons.Contains(focus))
                {
                    W.SendMessageW(focus, W.BM_CLICK, 0, 0);
                }

                break;
        }
    }

    private void Save()
    {
        var settings = SettingsFormModel.ToSettings(
            _budsPlayback.Selected,
            _budsCapture.Selected,
            _speakerPlayback.Selected,
            _speakerCapture.Selected,
            IsChecked(_switchOnConnect),
            IsChecked(_switchOnDisconnect),
            IsChecked(_showTaskbarBattery));
        if (settings is null)
        {
            Dialogs.ShowWarning(Handle, Strings.SettingsForm_PlaybackRequired);
            return;
        }

        var error = _save(settings);
        if (error is not null)
        {
            Dialogs.ShowWarning(Handle, $"{Strings.SettingsForm_SaveFailedMessage}{Environment.NewLine}{Environment.NewLine}{error}");
            return;
        }

        Dispose();
    }

    private Combo NewCombo(string label, DeviceSelection selection)
    {
        var labelHandle = Child("STATIC", label, W.SS_LEFT);
        var comboHandle = Child("COMBOBOX", "", W.CBS_DROPDOWNLIST | W.WS_VSCROLL | W.WS_TABSTOP | W.WS_GROUP);
        foreach (var choice in selection.Choices)
        {
            W.SendMessageW(comboHandle, W.CB_ADDSTRING, 0, choice.ToString());
        }

        W.SendMessageW(comboHandle, W.CB_SETCURSEL, selection.SelectedIndex, 0);
        return new Combo(labelHandle, comboHandle, selection.Choices);
    }

    private nint Child(string className, string text, uint style, int id = 0)
    {
        var hwnd = W.CreateWindowExW(
            0, className, text, W.WS_CHILD | W.WS_VISIBLE | style, 0, 0, 0, 0, Handle, id, W.GetModuleHandleW(null), 0);
        if (hwnd == 0)
        {
            throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastPInvokeError());
        }

        W.SendMessageW(hwnd, W.WM_SETFONT, _font, 1);
        return hwnd;
    }

    private int S(int value) => (int)Math.Round(value * _scale);

    /// <summary>
    /// WinForms 版の並び（上から注意書き・接続時の枠・切断時の枠・残量表示・ボタン）に合わせて置き、窓の大きさを決めて画面の中央に出す。
    /// </summary>
    private void Layout(nint connectGroup, nint disconnectGroup, nint saveButton, nint cancelButton)
    {
        var dc = W.GetDC(Handle);
        var previousFont = W.SelectObject(dc, _font);
        try
        {
            var margin = S(BaseMargin);
            var gap = S(BaseGap);
            var groupPadding = S(BaseGroupPadding);
            var comboWidth = S(BaseComboWidth);
            var noticeMaxWidth = comboWidth + S(BaseNoticeExtra);
            var textHeight = TextSize(dc, "Ag").cy;
            var comboHeight = ClosedHeight(_budsPlayback.ComboHandle);
            var left = S(BasePadding) + margin;
            var top = S(BasePadding) + margin;

            // 2 つの枠で、ラベルの列の幅をそろえる
            var labels = new[] { _budsPlayback, _budsCapture, _speakerPlayback, _speakerCapture };
            var labelWidth = labels.Max(combo => TextSize(dc, StripMnemonic(GetLabel(combo))).cx);
            var checks = new[] { _switchOnConnect, _switchOnDisconnect, _showTaskbarBattery }.ToDictionary(h => h, h => CheckSize(dc, h, textHeight));
            var innerWidth = Math.Max(Math.Max(checks[_switchOnConnect].cx, checks[_switchOnDisconnect].cx), labelWidth + gap + comboWidth);
            var groupWidth = innerWidth + groupPadding * 2;

            var y = top;
            var contentWidth = groupWidth;
            foreach (var notice in _notices)
            {
                var rect = new W.RECT { Right = noticeMaxWidth };
                W.DrawTextW(dc, GetText(notice), -1, ref rect, W.DT_CALCRECT | W.DT_WORDBREAK | W.DT_NOPREFIX);
                Place(notice, left, y, rect.Right, rect.Bottom);
                contentWidth = Math.Max(contentWidth, rect.Right);
                y += rect.Bottom + S(BaseNoticeBottom) + margin;
            }

            y = PlaceGroup(connectGroup, _switchOnConnect, _budsPlayback, _budsCapture, left, y) + margin * 2;
            y = PlaceGroup(disconnectGroup, _switchOnDisconnect, _speakerPlayback, _speakerCapture, left, y) + margin * 2;

            var battery = checks[_showTaskbarBattery];
            Place(_showTaskbarBattery, left, y, battery.cx, battery.cy);
            contentWidth = Math.Max(contentWidth, battery.cx);
            y += battery.cy + margin * 2 + gap;

            var saveSize = ButtonSize(saveButton);
            var cancelSize = ButtonSize(cancelButton);
            var buttonHeight = Math.Max(saveSize.cy, cancelSize.cy);
            contentWidth = Math.Max(contentWidth, saveSize.cx + gap + cancelSize.cx);
            var right = left + contentWidth;
            Place(cancelButton, right - cancelSize.cx, y, cancelSize.cx, buttonHeight);
            Place(saveButton, right - cancelSize.cx - gap - saveSize.cx, y, saveSize.cx, buttonHeight);
            y += buttonHeight;

            var clientWidth = right + margin + S(BasePadding);
            var clientHeight = y + margin + S(BasePadding);
            var frame = new W.RECT { Right = clientWidth, Bottom = clientHeight };
            W.AdjustWindowRectEx(ref frame, W.WS_OVERLAPPED | W.WS_CAPTION | W.WS_SYSMENU, false, W.WS_EX_DLGMODALFRAME | W.WS_EX_CONTROLPARENT | W.WS_EX_APPWINDOW);
            var width = frame.Right - frame.Left;
            var height = frame.Bottom - frame.Top;
            var area = WorkArea();
            var x = area.Left + Math.Max(0, (area.Right - area.Left - width) / 2);
            var windowTop = area.Top + Math.Max(0, (area.Bottom - area.Top - height) / 2);
            W.SetWindowPos(Handle, 0, x, windowTop, width, height, W.SWP_NOZORDER | W.SWP_NOACTIVATE);

            int PlaceGroup(nint group, nint toggle, Combo first, Combo second, int x0, int y0)
            {
                var innerLeft = x0 + groupPadding;
                // 枠の題の行の下から中身を置く
                var row = y0 + textHeight + groupPadding / 2;
                var toggleSize = checks[toggle];
                Place(toggle, innerLeft, row, toggleSize.cx, toggleSize.cy);
                row += toggleSize.cy + gap;
                foreach (var combo in new[] { first, second })
                {
                    Place(combo.LabelHandle, innerLeft, row + (comboHeight - textHeight) / 2, labelWidth, textHeight);
                    Place(combo.ComboHandle, innerLeft + labelWidth + gap, row, comboWidth, S(BaseDropDownHeight));
                    row += comboHeight + gap;
                }

                var bottom = row - gap + groupPadding;
                Place(group, x0, y0, groupWidth, bottom - y0);
                return bottom;
            }
        }
        finally
        {
            W.SelectObject(dc, previousFont);
            W.ReleaseDC(Handle, dc);
        }
    }

    private static void Place(nint hwnd, int x, int y, int width, int height) =>
        W.SetWindowPos(hwnd, 0, x, y, width, height, W.SWP_NOZORDER | W.SWP_NOACTIVATE);

    private static int ClosedHeight(nint combo) =>
        W.GetWindowRect(combo, out var rect) ? rect.Bottom - rect.Top : 0;

    /// <summary>チェックボックスの大きさ。BCM_GETIDEALSIZE が答えなければ、文言の幅に四角の分を足す</summary>
    private W.SIZE CheckSize(nint dc, nint checkbox, int textHeight)
    {
        var size = IdealSize(checkbox);
        if (size.cx > 0 && size.cy > 0)
        {
            return size;
        }

        var text = TextSize(dc, StripMnemonic(GetText(checkbox)));
        return new W.SIZE { cx = text.cx + S(20), cy = Math.Max(textHeight, S(17)) };
    }

    private W.SIZE ButtonSize(nint button)
    {
        var size = IdealSize(button);
        return new W.SIZE { cx = Math.Max(size.cx + S(BaseGap) * 2, S(BaseButtonMinWidth)), cy = Math.Max(size.cy, S(BaseButtonMinHeight)) };
    }

    /// <summary>ボタン・チェックボックスの、文言がちょうど収まる大きさ（コモンコントロール v6 の BCM_GETIDEALSIZE）</summary>
    private static unsafe W.SIZE IdealSize(nint button)
    {
        var size = new W.SIZE();
        W.SendMessageW(button, W.BCM_GETIDEALSIZE, 0, (nint)(&size));
        return size;
    }

    private static W.SIZE TextSize(nint dc, string text)
    {
        W.GetTextExtentPoint32W(dc, text, text.Length, out var size);
        return size;
    }

    private static string GetLabel(Combo combo) => GetText(combo.LabelHandle);

    private static unsafe string GetText(nint hwnd)
    {
        const uint WM_GETTEXT = 0x000D;
        const uint WM_GETTEXTLENGTH = 0x000E;
        var length = (int)W.SendMessageW(hwnd, WM_GETTEXTLENGTH, 0, 0);
        var buffer = new char[length + 1];
        fixed (char* p = buffer)
        {
            W.SendMessageW(hwnd, WM_GETTEXT, buffer.Length, (nint)p);
        }

        return new string(buffer, 0, length);
    }

    /// <summary>アクセスキーの「&amp;」を除く（「&amp;&amp;」は「&amp;」として残す）。幅を測るため</summary>
    internal static string StripMnemonic(string text) =>
        text.Replace("&&", "\u0001", StringComparison.Ordinal).Replace("&", "", StringComparison.Ordinal).Replace("\u0001", "&", StringComparison.Ordinal);

    private static unsafe W.RECT WorkArea()
    {
        var rect = new W.RECT();
        if (!W.SystemParametersInfoW(W.SPI_GETWORKAREA, 0, &rect, 0))
        {
            rect = new W.RECT { Right = 1024, Bottom = 768 };
        }

        return rect;
    }

    private static unsafe nint CreateMessageFont()
    {
        var metrics = new W.NONCLIENTMETRICSW { cbSize = (uint)sizeof(W.NONCLIENTMETRICSW) };
        if (!W.SystemParametersInfoW(W.SPI_GETNONCLIENTMETRICS, metrics.cbSize, &metrics, 0))
        {
            throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastPInvokeError());
        }

        var font = W.CreateFontIndirectW(in metrics.lfMessageFont);
        if (font == 0)
        {
            throw new InvalidOperationException("CreateFontIndirect failed.");
        }

        return font;
    }

    private static void SetCheck(nint checkbox, bool value) =>
        W.SendMessageW(checkbox, W.BM_SETCHECK, value ? (nint)W.BST_CHECKED : 0, 0);

    private static bool IsChecked(nint checkbox) =>
        W.SendMessageW(checkbox, W.BM_GETCHECK, 0, 0) == (nint)W.BST_CHECKED;

    private sealed record Combo(nint LabelHandle, nint ComboHandle, IReadOnlyList<DeviceChoice> Choices)
    {
        public DeviceChoice? Selected
        {
            get
            {
                var index = (int)W.SendMessageW(ComboHandle, W.CB_GETCURSEL, 0, 0);
                return index >= 0 && index < Choices.Count ? Choices[index] : null;
            }
        }
    }
}
