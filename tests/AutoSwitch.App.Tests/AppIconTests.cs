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
}
