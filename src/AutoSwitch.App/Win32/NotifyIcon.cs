namespace AutoSwitch.App.Win32;

/// <summary>
/// 通知領域（トレイ）のアイコン（WinForms の NotifyIcon の代わり）。UI スレッドで使う。
/// 知らせは MessageWindow の TrayCallbackMessage に届く（NOTIFYICON_VERSION_4 の形。lParam の下位がイベント）。
/// Explorer の再起動（TaskbarCreated）を受けたら Show をもう一度呼ぶ。
/// </summary>
internal sealed unsafe class NotifyIcon : IDisposable
{
    private const uint IconId = 1;

    // 標準のツールチップの上限は 128 文字（終わりの NUL を含む）
    private const int TipCapacity = 128;

    private readonly MessageWindow _window;
    private nint _icon;
    private string _tip = "";
    private bool _visible;

    public NotifyIcon(MessageWindow window)
    {
        _window = window;
    }

    /// <summary>アイコン（HICON）を替える。持ち主は呼び出し側（NotifyIcon は解放しない）</summary>
    public void SetIcon(nint icon)
    {
        _icon = icon;
        Update(Win32.NIM_MODIFY);
    }

    public void SetTip(string tip)
    {
        _tip = tip;
        Update(Win32.NIM_MODIFY);
    }

    /// <summary>出す。出ていても出し直す（Explorer の再起動のあとに呼ぶ）</summary>
    public void Show()
    {
        if (_visible)
        {
            // Explorer が作り直されていれば消すものは無いが、念のため消してから足す
            Send(Win32.NIM_DELETE, 0);
        }

        _visible = true;
        if (!Send(Win32.NIM_ADD, Win32.NIF_MESSAGE | Win32.NIF_ICON | Win32.NIF_TIP | Win32.NIF_SHOWTIP))
        {
            // Explorer がまだ動いていないときは失敗する。TaskbarCreated のときに出し直す
            return;
        }

        var data = NewData(0);
        data.uTimeoutOrVersion = Win32.NOTIFYICON_VERSION_4;
        Win32.Shell_NotifyIconW(Win32.NIM_SETVERSION, in data);
    }

    public void Hide()
    {
        if (!_visible)
        {
            return;
        }

        _visible = false;
        Send(Win32.NIM_DELETE, 0);
    }

    public void Dispose() => Hide();

    private void Update(uint message)
    {
        if (_visible)
        {
            Send(message, Win32.NIF_ICON | Win32.NIF_TIP | Win32.NIF_SHOWTIP);
        }
    }

    private bool Send(uint message, uint flags)
    {
        var data = NewData(flags);
        return Win32.Shell_NotifyIconW(message, in data);
    }

    private Win32.NOTIFYICONDATAW NewData(uint flags)
    {
        var data = new Win32.NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(Win32.NOTIFYICONDATAW),
            hWnd = _window.Handle,
            uID = IconId,
            uFlags = flags,
            uCallbackMessage = MessageWindow.TrayCallbackMessage,
            hIcon = _icon,
        };

        var length = Math.Min(_tip.Length, TipCapacity - 1);
        for (var i = 0; i < length; i++)
        {
            data.szTip[i] = _tip[i];
        }

        data.szTip[length] = '\0';
        return data;
    }
}
