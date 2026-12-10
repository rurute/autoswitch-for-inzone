using W = AutoSwitch.App.Win32.Win32;

namespace AutoSwitch.App;

/// <summary>
/// exe のリソースに入ったアプリのアイコン（app.ico、csproj の ApplicationIcon）を読み、ウィンドウに付ける（Issue #14）。
/// </summary>
internal static class AppIcon
{
    /// <summary>.NET SDK が ApplicationIcon から作るアイコングループのリソース ID</summary>
    public const int ResourceId = 32512;

    /// <summary>
    /// module のリソースから、size px のアイコンを読む。見つからなければ 0（例外にしない。アイコンが無くても画面は開ける）。
    /// LR_SHARED で読むので、呼び出し側は解放しない。
    /// </summary>
    public static nint Load(nint module, int size) =>
        W.LoadImageW(module, ResourceId, W.IMAGE_ICON, size, size, W.LR_SHARED);

    /// <summary>自分の exe のアイコンを、タイトルバー・Alt+Tab・タスクバー用に hwnd に付ける</summary>
    public static void Apply(nint hwnd)
    {
        var module = W.GetModuleHandleW(null);
        var big = Load(module, W.GetSystemMetrics(W.SM_CXICON));
        if (big != 0)
        {
            W.SendMessageW(hwnd, W.WM_SETICON, W.ICON_BIG, big);
        }

        var small = Load(module, W.GetSystemMetrics(W.SM_CXSMICON));
        if (small != 0)
        {
            W.SendMessageW(hwnd, W.WM_SETICON, W.ICON_SMALL, small);
        }
    }
}
