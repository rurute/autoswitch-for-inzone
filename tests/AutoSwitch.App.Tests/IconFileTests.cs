using AutoSwitch.Core;

namespace AutoSwitch.App.Tests;

/// <summary>
/// アプリのアイコン（app.ico）の読み書きと、commit した app.ico が描画と食い違っていないことを確かめる（Issue #14）。
/// 期待値は spec から決める: 大きさは 16・20・24・32・40・48・64・256、絵柄はトレイの「接続中」（TrayIcons.Render）。
/// </summary>
public sealed class IconFileTests
{
    [Fact]
    public void 往復_大きさと画素が保たれる()
    {
        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 256];
        var images = sizes.Select(size => TrayIcons.Render(HeadsetState.Connected, size)).ToList();
        var read = IconFile.Read(IconFile.Write(images));

        Assert.Equal(sizes, read.Select(i => i.Width));
        Assert.Equal(sizes, read.Select(i => i.Height));
        for (var n = 0; n < images.Count; n++)
        {
            // 半透明の縁も含めて各チャネル ±2（premultiplied と straight の往復の丸め）
            AssertPixelsNear(images[n], read[n], tolerance: 2);
        }
    }

    [Fact]
    public void 書き出し_256はディレクトリに0と書く()
    {
        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 256];
        var bytes = IconFile.Write(sizes.Select(size => TrayIcons.Render(HeadsetState.Connected, size)).ToList());

        Assert.Equal(0, BitConverter.ToUInt16(bytes, 0)); // reserved
        Assert.Equal(1, BitConverter.ToUInt16(bytes, 2)); // type = icon
        Assert.Equal(8, BitConverter.ToUInt16(bytes, 4)); // count
        var last = 6 + (16 * 7);
        Assert.Equal(0, bytes[last]); // width 256 → 0
        Assert.Equal(0, bytes[last + 1]); // height 256 → 0
        Assert.Equal(32, BitConverter.ToUInt16(bytes, last + 6)); // bit count
    }

    [Fact]
    public void RenderAppIcon_接続中の絵柄を8つの大きさで描く()
    {
        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 256];
        var images = IconFile.RenderAppIcon();

        Assert.Equal(sizes, images.Select(i => i.Width));
        for (var n = 0; n < sizes.Length; n++)
        {
            AssertPixelsNear(TrayIcons.Render(HeadsetState.Connected, sizes[n]), images[n], tolerance: 0);
        }
    }

    [Fact]
    public void 正方形でない画像は受け付けない() =>
        Assert.Throws<ArgumentException>(() => IconFile.Write([new PixelImage(16, 8, new byte[16 * 8 * 4])]));

    [Fact]
    public void AppIco_描画と一致する()
    {
        // 期待値は spec から決める（IconFile.Sizes や RenderAppIcon を使わない）
        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 256];
        var committed = IconFile.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "app.ico")));

        Assert.Equal(sizes, committed.Select(i => i.Width));
        for (var n = 0; n < sizes.Length; n++)
        {
            // GDI+ の環境の差を許す。描画を変えて app.ico を作り直し忘れたときは、これを超えて外れる
            AssertPixelsNear(TrayIcons.Render(HeadsetState.Connected, sizes[n]), committed[n], tolerance: 8);
        }
    }

    private static void AssertPixelsNear(PixelImage expected, PixelImage actual, int tolerance)
    {
        Assert.Equal(expected.Size, actual.Size);
        var e = expected.Pixels;
        var a = actual.Pixels;
        for (var i = 0; i < e.Length; i++)
        {
            if (Math.Abs(e[i] - a[i]) > tolerance)
            {
                var pixel = i / 4;
                Assert.Fail($"{expected.Width}px: ({pixel % expected.Width}, {pixel / expected.Width}) のチャネル {i % 4} が {a[i]}（期待 {e[i]}、許す差 {tolerance}）");
            }
        }
    }
}
