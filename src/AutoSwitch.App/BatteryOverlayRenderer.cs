using System.Drawing;
using AutoSwitch.Core;

namespace AutoSwitch.App;

/// <summary>
/// タスクバーの残量表示（左にヘッドホンの絵、右に「78%」）を、背景が透明な画像に描く（GDI+）。
/// 絵と文字はダークのタスクバーで白、ライトで黒。残量が少ないときは数字と % だけオレンジにする。
/// 大きさは 96 dpi を基準に dpi に合わせて拡大する。
/// </summary>
internal static class BatteryOverlayRenderer
{
    private static readonly Color DarkLow = Color.FromArgb(255, 0xFF, 0x9F, 0x43);
    private static readonly Color LightLow = Color.FromArgb(255, 0xC2, 0x41, 0x0C);

    // 96 dpi のときの寸法（ピクセル）
    private const int BaseHeight = 32;
    private const float BaseFontSize = 13f;
    private const float BaseGlyphSide = 16f;
    private const float BaseGap = 4f;
    private const float BasePadding = 1f;

    /// <summary>
    /// 描いた結果（premultiplied な BGRA。UpdateLayeredWindow にそのまま渡せる）を返す。
    /// </summary>
    public static PixelImage Render(int level, bool lightTheme, int dpi)
    {
        var scale = dpi / 96f;
        var height = BaseHeight * dpi / 96;
        var glyphSide = BaseGlyphSide * scale;
        var gap = BaseGap * scale;
        var padding = BasePadding * scale;

        var foreground = lightTheme ? Color.Black : Color.White;
        var textColor = BatteryDisplay.ToneFor(level) == BatteryTone.Low
            ? (lightTheme ? LightLow : DarkLow)
            : foreground;
        var text = $"{level}%";

        using var font = new GdiPlusFont("Segoe UI", BaseFontSize * scale);
        using var format = GdiPlusStringFormat.TypographicNoWrapCentered();

        var textWidth = MeasureTextWidth(text, font, format);
        var width = (int)Math.Ceiling(padding + glyphSide + gap + textWidth + padding);

        using var canvas = new GdiPlusCanvas(width, height, premultiplied: true);
        canvas.Clear(Color.Transparent);
        canvas.SetAntiAlias();
        canvas.SetPixelOffsetHighQuality();
        // 透過の上に描くので ClearType は使わない（色のにじみが縁に残る）
        canvas.SetTextAntiAliasGridFit();

        var glyphTop = (height - glyphSide) / 2f;
        var state = canvas.Save();
        canvas.Translate(padding, glyphTop);
        canvas.Scale(glyphSide / 16f, glyphSide / 16f);
        HeadphonesGlyph.Draw(canvas, foreground);
        canvas.Restore(state);

        var textLeft = padding + glyphSide + gap;
        canvas.DrawString(text, font, textColor, new RectangleF(textLeft, 0f, textWidth + padding, height), format);

        return canvas.ToPixelImage();
    }

    private static float MeasureTextWidth(string text, GdiPlusFont font, GdiPlusStringFormat format)
    {
        using var probe = new GdiPlusCanvas(1, 1, premultiplied: true);
        probe.SetTextAntiAliasGridFit();
        return probe.MeasureStringWidth(text, font, format);
    }
}

/// <summary>
/// ヘッドホンの形（16 単位のグリッド）。トレイのアイコン（タイルの上）と残量表示（タイルなし）で同じものを描く。
/// </summary>
internal static class HeadphonesGlyph
{
    public static void Draw(GdiPlusCanvas canvas, Color color)
    {
        using (var band = new GdiPlusPath())
        {
            band.AddLine(3.2f, 9.6f, 3.2f, 8.2f);
            band.AddArc(3.2f, 3.4f, 9.6f, 9.6f, 180f, 180f);
            band.AddLine(12.8f, 8.2f, 12.8f, 9.6f);
            canvas.DrawPath(band, color, 1.9f, roundEnds: true);
        }

        using var left = GdiPlusPath.RoundedRectangle(1.6f, 8.6f, 3.8f, 5.8f, 1.3f);
        using var right = GdiPlusPath.RoundedRectangle(10.6f, 8.6f, 3.8f, 5.8f, 1.3f);
        canvas.FillPath(left, color);
        canvas.FillPath(right, color);
    }
}
