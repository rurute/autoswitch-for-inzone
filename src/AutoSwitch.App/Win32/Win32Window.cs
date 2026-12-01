using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AutoSwitch.App.Win32;

/// <summary>
/// Win32 の窓と、C# のオブジェクトをつなぐ土台（WinForms の NativeWindow の代わり）。UI スレッドで作り、UI スレッドから使う。
/// 窓のメッセージは WndProc（上書きできる）に届く。WndProc から出た例外はネイティブのコードへ投げ返さず、
/// UnhandledException（Program が設定する）へ渡す（WinForms の Application.ThreadException の代わり）。
/// </summary>
internal abstract unsafe class Win32Window : IDisposable
{
    private static readonly HashSet<string> RegisteredClasses = new(StringComparer.Ordinal);

    private GCHandle _self;
    private nint _handle;

    /// <summary>窓のメッセージの処理で捕まえ損ねた例外を受け取る。UI スレッドで呼ばれる</summary>
    public static Action<Exception>? UnhandledException { get; set; }

    /// <summary>窓のハンドル。作る前と破棄したあとは 0。どのスレッドから読んでもよい</summary>
    public nint Handle => Volatile.Read(ref _handle);

    public bool IsAlive => Handle != 0;

    /// <summary>窓を作る。背景のブラシは 0 なら塗らない。失敗は Win32Exception で知らせる</summary>
    protected void CreateWindow(string className, string? title, uint style, uint exStyle, int x, int y, int width, int height, nint parent, nint background = 0)
    {
        Register(className, background);
        _self = GCHandle.Alloc(this);
        var hwnd = Win32.CreateWindowExW(exStyle, className, title, style, x, y, width, height, parent, 0, Win32.GetModuleHandleW(null), GCHandle.ToIntPtr(_self));
        if (hwnd == 0)
        {
            var error = Marshal.GetLastPInvokeError();
            if (_self.IsAllocated)
            {
                _self.Free();
            }

            throw new Win32Exception(error);
        }
    }

    /// <summary>既定では DefWindowProc に任せる</summary>
    protected virtual nint WndProc(uint message, nint wParam, nint lParam) =>
        Win32.DefWindowProcW(Handle, message, wParam, lParam);

    /// <summary>窓が壊されたあと（WM_NCDESTROY）に呼ばれる</summary>
    protected virtual void OnDestroyed()
    {
    }

    public virtual void Dispose()
    {
        var handle = Handle;
        if (handle != 0)
        {
            Win32.DestroyWindow(handle);
        }
    }

    private static void Register(string className, nint background)
    {
        if (!RegisteredClasses.Add(className))
        {
            return;
        }

        fixed (char* name = className)
        {
            var windowClass = new Win32.WNDCLASSEXW
            {
                cbSize = (uint)sizeof(Win32.WNDCLASSEXW),
                lpfnWndProc = &WndProcEntry,
                hInstance = Win32.GetModuleHandleW(null),
                hCursor = Win32.LoadCursorW(0, Win32.IDC_ARROW),
                hbrBackground = background,
                lpszClassName = name,
            };

            if (Win32.RegisterClassExW(in windowClass) == 0)
            {
                var error = Marshal.GetLastPInvokeError();
                RegisteredClasses.Remove(className);
                throw new Win32Exception(error);
            }
        }
    }

    [UnmanagedCallersOnly]
    private static nint WndProcEntry(nint hwnd, uint message, nint wParam, nint lParam)
    {
        try
        {
            Win32Window? window;
            if (message == Win32.WM_NCCREATE)
            {
                var parameters = ((Win32.CREATESTRUCTW*)lParam)->lpCreateParams;
                window = GCHandle.FromIntPtr(parameters).Target as Win32Window;
                if (window is not null)
                {
                    Volatile.Write(ref window._handle, hwnd);
                    Win32.SetWindowLongPtrW(hwnd, Win32.GWLP_USERDATA, parameters);
                }
            }
            else
            {
                var stored = Win32.GetWindowLongPtrW(hwnd, Win32.GWLP_USERDATA);
                window = stored == 0 ? null : GCHandle.FromIntPtr(stored).Target as Win32Window;
            }

            if (window is null)
            {
                return Win32.DefWindowProcW(hwnd, message, wParam, lParam);
            }

            if (message == Win32.WM_NCDESTROY)
            {
                var result = Win32.DefWindowProcW(hwnd, message, wParam, lParam);
                Win32.SetWindowLongPtrW(hwnd, Win32.GWLP_USERDATA, 0);
                Volatile.Write(ref window._handle, 0);
                if (window._self.IsAllocated)
                {
                    window._self.Free();
                }

                window.OnDestroyed();
                return result;
            }

            return window.WndProc(message, wParam, lParam);
        }
        catch (Exception ex)
        {
            Report(ex);
            return 0;
        }
    }

    internal static void Report(Exception ex)
    {
        try
        {
            UnhandledException?.Invoke(ex);
        }
        catch (Exception)
        {
            // 知らせる経路の失敗では、これ以上できることがない
        }
    }
}

/// <summary>
/// メッセージループ（WinForms の Application.Run の代わり）。設定画面が開いていれば、そのキーボード操作（Tab・Esc・アクセスキー）を
/// IsDialogMessage に任せる。Quit で抜ける。
/// </summary>
internal static class MessageLoop
{
    /// <summary>キーボード操作をダイアログとして扱う窓（開いている設定画面）。無ければ 0</summary>
    public static nint DialogWindow { get; set; }

    public static void Run()
    {
        while (true)
        {
            var result = Win32.GetMessageW(out var message, 0, 0, 0);
            if (result <= 0)
            {
                // 0 は WM_QUIT、-1 は失敗。どちらでも抜ける
                return;
            }

            var dialog = DialogWindow;
            if (dialog != 0 && Win32.IsDialogMessageW(dialog, ref message))
            {
                continue;
            }

            Win32.TranslateMessage(in message);
            Win32.DispatchMessageW(in message);
        }
    }

    public static void Quit(int exitCode = 0) => Win32.PostQuitMessage(exitCode);
}

/// <summary>
/// 見えないトップレベルの窓。監視スレッドから UI スレッドへ処理を渡す（Control.BeginInvoke の代わり）、
/// トレイのアイコンの知らせ、Explorer の再起動の知らせ（TaskbarCreated）を受ける。
/// メッセージ専用の窓（HWND_MESSAGE）にしないのは、TaskbarCreated などの一斉送信が届かないため。
/// </summary>
internal sealed class MessageWindow : Win32Window
{
    private const uint InvokeMessage = Win32.WM_APP + 1;

    /// <summary>トレイのアイコンの知らせに使うメッセージ</summary>
    public const uint TrayCallbackMessage = Win32.WM_APP + 2;

    private static readonly uint TaskbarCreatedMessage = Win32.RegisterWindowMessageW("TaskbarCreated");

    private readonly ConcurrentQueue<Action> _queue = new();

    public MessageWindow()
    {
        CreateWindow("AutoSwitchForInzone.MessageWindow", "AutoSwitch for INZONE", Win32.WS_OVERLAPPED, 0, 0, 0, 0, 0, 0);
    }

    /// <summary>トレイのアイコンの知らせ（wParam, lParam）。UI スレッドで発火する</summary>
    public event Action<nint, nint>? TrayCallback;

    /// <summary>Explorer が作り直された（トレイのアイコンを出し直す）。UI スレッドで発火する</summary>
    public event Action? TaskbarCreated;

    /// <summary>
    /// action を UI スレッドで実行するよう頼む。どのスレッドからでも呼べる。窓が無くて頼めなければ false。
    /// action の例外は UnhandledException へ流れる（BeginInvoke の例外が Application.ThreadException へ流れたのと同じ）
    /// </summary>
    public bool Post(Action action)
    {
        var handle = Handle;
        if (handle == 0)
        {
            return false;
        }

        _queue.Enqueue(action);
        return Win32.PostMessageW(handle, InvokeMessage, 0, 0);
    }

    protected override nint WndProc(uint message, nint wParam, nint lParam)
    {
        if (message == InvokeMessage)
        {
            while (_queue.TryDequeue(out var action))
            {
                action();
            }

            return 0;
        }

        if (message == TrayCallbackMessage)
        {
            TrayCallback?.Invoke(wParam, lParam);
            return 0;
        }

        if (TaskbarCreatedMessage != 0 && message == TaskbarCreatedMessage)
        {
            TaskbarCreated?.Invoke();
            return 0;
        }

        return base.WndProc(message, wParam, lParam);
    }

    protected override void OnDestroyed()
    {
        TrayCallback = null;
        TaskbarCreated = null;
        _queue.Clear();
    }
}

/// <summary>
/// UI スレッドのタイマー（System.Windows.Forms.Timer の代わり）。メッセージ専用の窓の WM_TIMER で Tick を発火する。
/// </summary>
internal sealed class UiTimer : Win32Window
{
    private const nuint TimerId = 1;
    private readonly uint _intervalMs;

    public UiTimer(uint intervalMs)
    {
        _intervalMs = intervalMs;
        CreateWindow("AutoSwitchForInzone.UiTimer", null, 0, 0, 0, 0, 0, 0, Win32.HWND_MESSAGE);
    }

    public event Action? Tick;

    /// <summary>始める（動いていれば、間隔を数え直す）。失敗は Win32Exception で知らせる</summary>
    public void Start()
    {
        if (Win32.SetTimer(Handle, TimerId, _intervalMs, 0) == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    public void Stop() => Win32.KillTimer(Handle, TimerId);

    protected override nint WndProc(uint message, nint wParam, nint lParam)
    {
        if (message == Win32.WM_TIMER && (nuint)wParam == TimerId)
        {
            Tick?.Invoke();
            return 0;
        }

        return base.WndProc(message, wParam, lParam);
    }

    public override void Dispose()
    {
        Tick = null;
        if (IsAlive)
        {
            Stop();
        }

        base.Dispose();
    }
}

/// <summary>MessageBox.Show の代わり。ボタンは OK だけ</summary>
internal static class Dialogs
{
    public const string Caption = "AutoSwitch for INZONE";

    public static void ShowWarning(nint owner, string text) => Show(owner, text, Win32.MB_ICONWARNING);

    public static void ShowError(nint owner, string text) => Show(owner, text, Win32.MB_ICONERROR);

    private static void Show(nint owner, string text, uint icon)
    {
        // 持ち主の窓が無い（トレイから出す）ときは、ほかのアプリの後ろに隠れないよう前面に出す
        var flags = Win32.MB_OK | icon | (owner == 0 ? Win32.MB_SETFOREGROUND : 0);
        Win32.MessageBoxW(owner, text, Caption, flags);
    }
}
