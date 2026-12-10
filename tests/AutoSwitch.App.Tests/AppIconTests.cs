using System.Runtime.InteropServices;
using W = AutoSwitch.App.Win32.Win32;

namespace AutoSwitch.App.Tests;

/// <summary>
/// アプリのアイコン（app.ico）が exe のリソースに入り、設定画面が読み込めることを確かめる（Issue #14）。
/// テストではアセンブリ（AutoSwitch.App.dll）を画像リソースとして開く。ApplicationIcon は dll にも同じリソースを入れる。
/// </summary>
public sealed class AppIconTests
{
    // LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_IMAGE_RESOURCE
    private const uint AsImageResource = 0x22;

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(48)]
    public void アセンブリにアイコンのリソースがある(int size)
    {
        var module = W.LoadLibraryExW(typeof(AppIcon).Assembly.Location, 0, AsImageResource);
        Assert.NotEqual(0, module);
        try
        {
            Assert.NotEqual(0, AppIcon.Load(module, size));
        }
        finally
        {
            W.FreeLibrary(module);
        }
    }

    // 画面の倍率ごとの SM_CXICON・SM_CXSMICON（システム DPI）。Apply と同じく大きい方を先に読み、
    // LR_SHARED のキャッシュが先に読んだ大きさを返さないこと（ぼやけない）を、返ったアイコンの幅で確かめる
    [Theory]
    [InlineData(32, 16)] // 100%
    [InlineData(40, 20)] // 125%
    [InlineData(48, 24)] // 150%
    [InlineData(64, 32)] // 200%
    public void 倍率ごとの大きさのアイコンが返る(int big, int small)
    {
        var module = W.LoadLibraryExW(typeof(AppIcon).Assembly.Location, 0, AsImageResource);
        Assert.NotEqual(0, module);
        try
        {
            Assert.Equal(big, IconWidth(AppIcon.Load(module, big)));
            Assert.Equal(small, IconWidth(AppIcon.Load(module, small)));
        }
        finally
        {
            W.FreeLibrary(module);
        }
    }

    private static int IconWidth(nint icon)
    {
        Assert.NotEqual(0, icon);
        Assert.True(Native.GetIconInfo(icon, out var info));
        try
        {
            Assert.NotEqual(0, Native.GetObjectW(info.Color, Marshal.SizeOf<Native.BITMAP>(), out var bitmap));
            return bitmap.Width;
        }
        finally
        {
            Native.DeleteObject(info.Color);
            Native.DeleteObject(info.Mask);
        }
    }

    // テストだけで使う（アプリには要らない）。テストのプロジェクトは unsafe を許さないので LibraryImport ではなく DllImport にする
    private static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct ICONINFO
        {
            public int IsIcon;
            public int HotspotX;
            public int HotspotY;
            public nint Mask;
            public nint Color;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BITMAP
        {
            public int Type;
            public int Width;
            public int Height;
            public int WidthBytes;
            public ushort Planes;
            public ushort BitsPixel;
            public nint Bits;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetIconInfo(nint icon, out ICONINFO info);

        [DllImport("gdi32.dll")]
        internal static extern int GetObjectW(nint handle, int size, out BITMAP bitmap);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DeleteObject(nint handle);
    }
}
