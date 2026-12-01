using System.Drawing;
using System.Runtime.InteropServices;

namespace AutoSwitch.App;

/// <summary>
/// GDI+ のフラット API（gdiplus.dll の Gdip* 関数）の薄い包み。System.Drawing.Common（WinForms と一緒に
/// WindowsDesktop に入っている）の代わりに、トレイのアイコンとタスクバーの残量表示を描く。
/// System.Drawing.Common も同じ関数を呼んでいるので、同じ順番で呼べば同じ見た目になる。
/// 色・座標の型（Color、RectangleF など）は基本のランタイムの System.Drawing.Primitives を使う。
/// GDI+ はプロセスで 1 回だけ、最初に使うときに始め、終わらせない（プロセスの終了で片付く）。
/// 失敗は InvalidOperationException で知らせる。
/// </summary>
internal static partial class GdiPlus
{
    private static readonly object StartGate = new();
    private static bool _started;

    internal static void EnsureStarted()
    {
        lock (StartGate)
        {
            if (_started)
            {
                return;
            }

            var input = new StartupInput { GdiplusVersion = 1 };
            Check(GdiplusStartup(out _, in input, 0), nameof(GdiplusStartup));
            _started = true;
        }
    }

    internal static void Check(int status, string function)
    {
        if (status != 0)
        {
            throw new InvalidOperationException($"GDI+ {function} failed (status {status})");
        }
    }

    internal static int ToArgb(Color color) => color.ToArgb();

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInput
    {
        public uint GdiplusVersion;
        public nint DebugEventCallback;
        public int SuppressBackgroundThread;
        public int SuppressExternalCodecs;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GpRectF
    {
        public float X;
        public float Y;
        public float Width;
        public float Height;

        public GpRectF(RectangleF rect)
        {
            X = rect.X;
            Y = rect.Y;
            Width = rect.Width;
            Height = rect.Height;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GpRect
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct BitmapData
    {
        public uint Width;
        public uint Height;
        public int Stride;
        public int PixelFormat;
        public nint Scan0;
        public nint Reserved;
    }

    internal const int PixelFormat32bppArgb = 0x0026200A;
    internal const int PixelFormat32bppPArgb = 0x000E200B;
    internal const int ImageLockModeRead = 1;
    internal const int SmoothingModeAntiAlias = 4;
    internal const int PixelOffsetModeHighQuality = 2;
    internal const int TextRenderingHintAntiAliasGridFit = 3;
    internal const int MatrixOrderPrepend = 0;
    internal const int UnitWorld = 0;
    internal const int UnitPixel = 2;
    internal const int LineCapRound = 2;
    internal const int LineJoinRound = 2;
    internal const int FillModeAlternate = 0;
    internal const int StringFormatFlagsNoWrap = 0x00001000;
    internal const int StringAlignmentCenter = 1;

    [LibraryImport("gdiplus.dll")]
    private static partial int GdiplusStartup(out nint token, in StartupInput input, nint output);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipCreateBitmapFromScan0(int width, int height, int stride, int format, nint scan0, out nint bitmap);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipDisposeImage(nint image);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipGetImageGraphicsContext(nint image, out nint graphics);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipDeleteGraphics(nint graphics);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipGraphicsClear(nint graphics, int argb);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipSetSmoothingMode(nint graphics, int mode);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipSetPixelOffsetMode(nint graphics, int mode);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipSetTextRenderingHint(nint graphics, int hint);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipTranslateWorldTransform(nint graphics, float dx, float dy, int order);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipScaleWorldTransform(nint graphics, float sx, float sy, int order);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipSaveGraphics(nint graphics, out uint state);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipRestoreGraphics(nint graphics, uint state);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipCreatePath(int fillMode, out nint path);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipDeletePath(nint path);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipAddPathLine(nint path, float x1, float y1, float x2, float y2);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipAddPathArc(nint path, float x, float y, float width, float height, float startAngle, float sweepAngle);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipClosePathFigure(nint path);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipCreatePen1(int argb, float width, int unit, out nint pen);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipDeletePen(nint pen);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipSetPenStartCap(nint pen, int cap);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipSetPenEndCap(nint pen, int cap);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipSetPenLineJoin(nint pen, int join);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipDrawPath(nint graphics, nint pen, nint path);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipFillPath(nint graphics, nint brush, nint path);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipCreateSolidFill(int argb, out nint brush);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipDeleteBrush(nint brush);

    [LibraryImport("gdiplus.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int GdipCreateFontFamilyFromName(string name, nint fontCollection, out nint family);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipGetGenericFontFamilySansSerif(out nint family);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipDeleteFontFamily(nint family);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipCreateFont(nint family, float emSize, int style, int unit, out nint font);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipDeleteFont(nint font);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipStringFormatGetGenericTypographic(out nint format);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipCloneStringFormat(nint format, out nint clone);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipDeleteStringFormat(nint format);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipGetStringFormatFlags(nint format, out int flags);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipSetStringFormatFlags(nint format, int flags);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipSetStringFormatLineAlign(nint format, int align);

    [LibraryImport("gdiplus.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int GdipMeasureString(
        nint graphics, string text, int length, nint font, in GpRectF layout, nint format, out GpRectF boundingBox, out int codepointsFitted, out int linesFilled);

    [LibraryImport("gdiplus.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int GdipDrawString(nint graphics, string text, int length, nint font, in GpRectF layout, nint format, nint brush);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipBitmapLockBits(nint bitmap, in GpRect rect, int flags, int format, ref BitmapData data);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipBitmapUnlockBits(nint bitmap, ref BitmapData data);

    [LibraryImport("gdiplus.dll")]
    internal static partial int GdipCreateHICONFromBitmap(nint bitmap, out nint icon);
}

/// <summary>
/// 描いた結果のピクセル。premultiplied な BGRA（1 ピクセル 4 バイト、上の行から）で持つ。
/// UpdateLayeredWindow にそのまま渡せる形。GetPixel は premultiplied を戻した色を返す（Bitmap.GetPixel と同じ）。
/// </summary>
internal sealed class PixelImage
{
    private readonly byte[] _pixels;

    public PixelImage(int width, int height, byte[] premultipliedBgra)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (premultipliedBgra.Length != width * height * 4)
        {
            throw new ArgumentException("The pixel buffer does not match the size.", nameof(premultipliedBgra));
        }

        Width = width;
        Height = height;
        _pixels = premultipliedBgra;
    }

    public int Width { get; }

    public int Height { get; }

    public Size Size => new(Width, Height);

    /// <summary>premultiplied な BGRA。書き換えない。</summary>
    public ReadOnlySpan<byte> Pixels => _pixels;

    public Color GetPixel(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);

        var i = (y * Width + x) * 4;
        int b = _pixels[i], g = _pixels[i + 1], r = _pixels[i + 2], a = _pixels[i + 3];
        if (a == 0)
        {
            return Color.FromArgb(0, 0, 0, 0);
        }

        return a == 255
            ? Color.FromArgb(255, r, g, b)
            : Color.FromArgb(a, Unpremultiply(r, a), Unpremultiply(g, a), Unpremultiply(b, a));
    }

    /// <summary>premultiplied な BGRA を、destination（Width * Height * 4 バイト以上）へ写す</summary>
    public void CopyTo(nint destination) => Marshal.Copy(_pixels, 0, destination, _pixels.Length);

    public bool SamePixels(PixelImage other) =>
        Width == other.Width && Height == other.Height && _pixels.AsSpan().SequenceEqual(other._pixels);

    private static int Unpremultiply(int value, int alpha) => Math.Min(255, (value * 255 + alpha / 2) / alpha);
}

/// <summary>GDI+ のビットマップと、そこへ描く Graphics。</summary>
internal sealed class GdiPlusCanvas : IDisposable
{
    private nint _bitmap;
    private nint _graphics;

    /// <param name="premultiplied">true なら 32bppPArgb（残量表示）、false なら 32bppArgb（トレイのアイコン）</param>
    public GdiPlusCanvas(int width, int height, bool premultiplied)
    {
        GdiPlus.EnsureStarted();
        Width = width;
        Height = height;
        try
        {
            var format = premultiplied ? GdiPlus.PixelFormat32bppPArgb : GdiPlus.PixelFormat32bppArgb;
            GdiPlus.Check(GdiPlus.GdipCreateBitmapFromScan0(width, height, 0, format, 0, out _bitmap), nameof(GdiPlus.GdipCreateBitmapFromScan0));
            GdiPlus.Check(GdiPlus.GdipGetImageGraphicsContext(_bitmap, out _graphics), nameof(GdiPlus.GdipGetImageGraphicsContext));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public int Width { get; }

    public int Height { get; }

    public void Clear(Color color) =>
        GdiPlus.Check(GdiPlus.GdipGraphicsClear(_graphics, GdiPlus.ToArgb(color)), nameof(GdiPlus.GdipGraphicsClear));

    public void SetAntiAlias() =>
        GdiPlus.Check(GdiPlus.GdipSetSmoothingMode(_graphics, GdiPlus.SmoothingModeAntiAlias), nameof(GdiPlus.GdipSetSmoothingMode));

    public void SetPixelOffsetHighQuality() =>
        GdiPlus.Check(GdiPlus.GdipSetPixelOffsetMode(_graphics, GdiPlus.PixelOffsetModeHighQuality), nameof(GdiPlus.GdipSetPixelOffsetMode));

    public void SetTextAntiAliasGridFit() =>
        GdiPlus.Check(GdiPlus.GdipSetTextRenderingHint(_graphics, GdiPlus.TextRenderingHintAntiAliasGridFit), nameof(GdiPlus.GdipSetTextRenderingHint));

    /// <summary>Graphics.TranslateTransform と同じ（行列の前に掛ける）</summary>
    public void Translate(float dx, float dy) =>
        GdiPlus.Check(GdiPlus.GdipTranslateWorldTransform(_graphics, dx, dy, GdiPlus.MatrixOrderPrepend), nameof(GdiPlus.GdipTranslateWorldTransform));

    /// <summary>Graphics.ScaleTransform と同じ（行列の前に掛ける）</summary>
    public void Scale(float sx, float sy) =>
        GdiPlus.Check(GdiPlus.GdipScaleWorldTransform(_graphics, sx, sy, GdiPlus.MatrixOrderPrepend), nameof(GdiPlus.GdipScaleWorldTransform));

    public uint Save()
    {
        GdiPlus.Check(GdiPlus.GdipSaveGraphics(_graphics, out var state), nameof(GdiPlus.GdipSaveGraphics));
        return state;
    }

    public void Restore(uint state) =>
        GdiPlus.Check(GdiPlus.GdipRestoreGraphics(_graphics, state), nameof(GdiPlus.GdipRestoreGraphics));

    /// <summary>線を引く。roundEnds なら線の両端とつなぎ目を丸くする（ヘッドバンド）</summary>
    public void DrawPath(GdiPlusPath path, Color color, float width, bool roundEnds)
    {
        GdiPlus.Check(GdiPlus.GdipCreatePen1(GdiPlus.ToArgb(color), width, GdiPlus.UnitWorld, out var pen), nameof(GdiPlus.GdipCreatePen1));
        try
        {
            if (roundEnds)
            {
                GdiPlus.Check(GdiPlus.GdipSetPenStartCap(pen, GdiPlus.LineCapRound), nameof(GdiPlus.GdipSetPenStartCap));
                GdiPlus.Check(GdiPlus.GdipSetPenEndCap(pen, GdiPlus.LineCapRound), nameof(GdiPlus.GdipSetPenEndCap));
                GdiPlus.Check(GdiPlus.GdipSetPenLineJoin(pen, GdiPlus.LineJoinRound), nameof(GdiPlus.GdipSetPenLineJoin));
            }

            GdiPlus.Check(GdiPlus.GdipDrawPath(_graphics, pen, path.Handle), nameof(GdiPlus.GdipDrawPath));
        }
        finally
        {
            GdiPlus.GdipDeletePen(pen);
        }
    }

    public void FillPath(GdiPlusPath path, Color color)
    {
        GdiPlus.Check(GdiPlus.GdipCreateSolidFill(GdiPlus.ToArgb(color), out var brush), nameof(GdiPlus.GdipCreateSolidFill));
        try
        {
            GdiPlus.Check(GdiPlus.GdipFillPath(_graphics, brush, path.Handle), nameof(GdiPlus.GdipFillPath));
        }
        finally
        {
            GdiPlus.GdipDeleteBrush(brush);
        }
    }

    /// <summary>Graphics.MeasureString(text, font, PointF.Empty, format).Width と同じ</summary>
    public float MeasureStringWidth(string text, GdiPlusFont font, GdiPlusStringFormat format)
    {
        var layout = new GdiPlus.GpRectF(RectangleF.Empty);
        GdiPlus.Check(
            GdiPlus.GdipMeasureString(_graphics, text, text.Length, font.Handle, in layout, format.Handle, out var box, out _, out _),
            nameof(GdiPlus.GdipMeasureString));
        return box.Width;
    }

    public void DrawString(string text, GdiPlusFont font, Color color, RectangleF layout, GdiPlusStringFormat format)
    {
        GdiPlus.Check(GdiPlus.GdipCreateSolidFill(GdiPlus.ToArgb(color), out var brush), nameof(GdiPlus.GdipCreateSolidFill));
        try
        {
            var rect = new GdiPlus.GpRectF(layout);
            GdiPlus.Check(GdiPlus.GdipDrawString(_graphics, text, text.Length, font.Handle, in rect, format.Handle, brush), nameof(GdiPlus.GdipDrawString));
        }
        finally
        {
            GdiPlus.GdipDeleteBrush(brush);
        }
    }

    /// <summary>いまの中身を premultiplied な BGRA として写す</summary>
    public PixelImage ToPixelImage()
    {
        var rect = new GdiPlus.GpRect { Width = Width, Height = Height };
        var data = new GdiPlus.BitmapData();
        GdiPlus.Check(
            GdiPlus.GdipBitmapLockBits(_bitmap, in rect, GdiPlus.ImageLockModeRead, GdiPlus.PixelFormat32bppPArgb, ref data),
            nameof(GdiPlus.GdipBitmapLockBits));
        try
        {
            var rowBytes = Width * 4;
            var pixels = new byte[rowBytes * Height];
            for (var y = 0; y < Height; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * rowBytes, rowBytes);
            }

            return new PixelImage(Width, Height, pixels);
        }
        finally
        {
            GdiPlus.GdipBitmapUnlockBits(_bitmap, ref data);
        }
    }

    /// <summary>いまの中身からアイコンを作る（Bitmap.GetHicon と同じ）。呼び出し側が DestroyIcon する</summary>
    public nint CreateHicon()
    {
        GdiPlus.Check(GdiPlus.GdipCreateHICONFromBitmap(_bitmap, out var icon), nameof(GdiPlus.GdipCreateHICONFromBitmap));
        return icon;
    }

    public void Dispose()
    {
        if (_graphics != 0)
        {
            GdiPlus.GdipDeleteGraphics(_graphics);
            _graphics = 0;
        }

        if (_bitmap != 0)
        {
            GdiPlus.GdipDisposeImage(_bitmap);
            _bitmap = 0;
        }
    }
}

/// <summary>GDI+ のパス（GraphicsPath）</summary>
internal sealed class GdiPlusPath : IDisposable
{
    public GdiPlusPath()
    {
        GdiPlus.EnsureStarted();
        GdiPlus.Check(GdiPlus.GdipCreatePath(GdiPlus.FillModeAlternate, out var handle), nameof(GdiPlus.GdipCreatePath));
        Handle = handle;
    }

    public nint Handle { get; private set; }

    public void AddLine(float x1, float y1, float x2, float y2) =>
        GdiPlus.Check(GdiPlus.GdipAddPathLine(Handle, x1, y1, x2, y2), nameof(GdiPlus.GdipAddPathLine));

    public void AddArc(float x, float y, float width, float height, float startAngle, float sweepAngle) =>
        GdiPlus.Check(GdiPlus.GdipAddPathArc(Handle, x, y, width, height, startAngle, sweepAngle), nameof(GdiPlus.GdipAddPathArc));

    public void CloseFigure() =>
        GdiPlus.Check(GdiPlus.GdipClosePathFigure(Handle), nameof(GdiPlus.GdipClosePathFigure));

    /// <summary>角の丸い四角（TrayIcons・BatteryOverlayRenderer の RoundedRectangle と同じ形）</summary>
    public static GdiPlusPath RoundedRectangle(float x, float y, float width, float height, float radius)
    {
        var diameter = radius * 2f;
        var path = new GdiPlusPath();
        try
        {
            path.AddArc(x, y, diameter, diameter, 180f, 90f);
            path.AddArc(x + width - diameter, y, diameter, diameter, 270f, 90f);
            path.AddArc(x + width - diameter, y + height - diameter, diameter, diameter, 0f, 90f);
            path.AddArc(x, y + height - diameter, diameter, diameter, 90f, 90f);
            path.CloseFigure();
            return path;
        }
        catch
        {
            path.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (Handle != 0)
        {
            GdiPlus.GdipDeletePath(Handle);
            Handle = 0;
        }
    }
}

/// <summary>GDI+ のフォント。大きさはピクセル。名前のフォントが無ければ既定のサンセリフにする（new Font と同じ）</summary>
internal sealed class GdiPlusFont : IDisposable
{
    private nint _family;

    public GdiPlusFont(string familyName, float sizeInPixels)
    {
        GdiPlus.EnsureStarted();
        try
        {
            if (GdiPlus.GdipCreateFontFamilyFromName(familyName, 0, out _family) != 0)
            {
                GdiPlus.Check(GdiPlus.GdipGetGenericFontFamilySansSerif(out _family), nameof(GdiPlus.GdipGetGenericFontFamilySansSerif));
            }

            GdiPlus.Check(GdiPlus.GdipCreateFont(_family, sizeInPixels, 0, GdiPlus.UnitPixel, out var font), nameof(GdiPlus.GdipCreateFont));
            Handle = font;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public nint Handle { get; private set; }

    public void Dispose()
    {
        if (Handle != 0)
        {
            GdiPlus.GdipDeleteFont(Handle);
            Handle = 0;
        }

        if (_family != 0)
        {
            GdiPlus.GdipDeleteFontFamily(_family);
            _family = 0;
        }
    }
}

/// <summary>GDI+ の StringFormat</summary>
internal sealed class GdiPlusStringFormat : IDisposable
{
    private GdiPlusStringFormat(nint handle) => Handle = handle;

    public nint Handle { get; private set; }

    /// <summary>StringFormat.GenericTypographic の複製に、折り返しなし・縦の中央寄せを足したもの</summary>
    public static GdiPlusStringFormat TypographicNoWrapCentered()
    {
        GdiPlus.EnsureStarted();
        GdiPlus.Check(GdiPlus.GdipStringFormatGetGenericTypographic(out var generic), nameof(GdiPlus.GdipStringFormatGetGenericTypographic));
        GdiPlus.Check(GdiPlus.GdipCloneStringFormat(generic, out var clone), nameof(GdiPlus.GdipCloneStringFormat));
        var format = new GdiPlusStringFormat(clone);
        try
        {
            GdiPlus.Check(GdiPlus.GdipGetStringFormatFlags(clone, out var flags), nameof(GdiPlus.GdipGetStringFormatFlags));
            GdiPlus.Check(GdiPlus.GdipSetStringFormatFlags(clone, flags | GdiPlus.StringFormatFlagsNoWrap), nameof(GdiPlus.GdipSetStringFormatFlags));
            GdiPlus.Check(GdiPlus.GdipSetStringFormatLineAlign(clone, GdiPlus.StringAlignmentCenter), nameof(GdiPlus.GdipSetStringFormatLineAlign));
            return format;
        }
        catch
        {
            format.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (Handle != 0)
        {
            GdiPlus.GdipDeleteStringFormat(Handle);
            Handle = 0;
        }
    }
}
