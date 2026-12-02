using System.Drawing;
using System.Runtime.InteropServices;
using AutoSwitch.Core;

namespace AutoSwitch.App;

/// <summary>
/// 3状態のトレイアイコン。起動時に GDI+ で描き、終了時にまとめて解放する。
/// spec §2 のとおり独自のアイコン生成ツールは作らず、テーマ・DPI の変更には追従しない。
/// 見た目は Issue rurute/inzone-auto-switch#10（角丸のタイルに白いヘッドホン。接続は紫、切断は灰色、不明は塗らずに枠だけ）。
/// アイコンは HICON で持ち、Dispose で DestroyIcon する。
/// </summary>
internal sealed class TrayIcons : IDisposable
{
    // 接続は INZONE Hub の紫系に寄せる
    private static readonly Color ConnectedFill = Color.FromArgb(255, 0x9d, 0x7b, 0xff);
    private static readonly Color DisconnectedFill = Color.FromArgb(255, 0x8b, 0x91, 0x99);
    private static readonly Color UnknownLine = Color.FromArgb(255, 0x9a, 0xa0, 0xa8);

    private const int SM_CXSMICON = 49;
    private const int SM_CYSMICON = 50;

    private readonly nint _connected;
    private readonly nint _disconnected;
    private readonly nint _unknown;

    public TrayIcons()
    {
        // 2つ目・3つ目の生成が失敗したとき、先に作ったアイコンを取り残さない
        var created = new List<nint>(3);
        try
        {
            _connected = Keep(created, Create(HeadsetState.Connected));
            _disconnected = Keep(created, Create(HeadsetState.Disconnected));
            _unknown = Keep(created, Create(HeadsetState.Unknown));
        }
        catch
        {
            foreach (var icon in created)
            {
                NativeMethods.DestroyIcon(icon);
            }

            throw;
        }
    }

    private static nint Keep(List<nint> created, nint icon)
    {
        created.Add(icon);
        return icon;
    }

    /// <summary>状態のアイコン（HICON）。TrayIcons が持ち続けるので、受け取った側は解放しない</summary>
    public nint For(HeadsetState state) => state switch
    {
        HeadsetState.Connected => _connected,
        HeadsetState.Disconnected => _disconnected,
        _ => _unknown,
    };

    public void Dispose()
    {
        NativeMethods.DestroyIcon(_connected);
        NativeMethods.DestroyIcon(_disconnected);
        NativeMethods.DestroyIcon(_unknown);
    }

    private static nint Create(HeadsetState state)
    {
        var side = Math.Max(16, Math.Min(GetSystemMetrics(SM_CXSMICON), GetSystemMetrics(SM_CYSMICON)));
        using var canvas = new GdiPlusCanvas(side, side, premultiplied: false);
        Draw(canvas, state, side);
        return canvas.CreateHicon();
    }

    /// <summary>
    /// 16 単位のグリッドで描いた形を side ピクセルへ拡大して描く。テストから実ピクセルを確かめるために internal にしている。
    /// </summary>
    internal static PixelImage Render(HeadsetState state, int side)
    {
        using var canvas = new GdiPlusCanvas(side, side, premultiplied: false);
        Draw(canvas, state, side);
        return canvas.ToPixelImage();
    }

    private static void Draw(GdiPlusCanvas canvas, HeadsetState state, int side)
    {
        canvas.SetAntiAlias();
        // 座標をピクセルの角に合わせ、グリッドの 0.5 がピクセルの中央に来るようにする
        canvas.SetPixelOffsetHighQuality();
        canvas.Clear(Color.Transparent);
        canvas.Scale(side / 16f, side / 16f);

        Color glyph;
        if (state == HeadsetState.Unknown)
        {
            using var tile = GdiPlusPath.RoundedRectangle(1f, 1f, 14f, 14f, 3.2f);
            canvas.DrawPath(tile, UnknownLine, 1.3f, roundEnds: false);
            glyph = UnknownLine;
        }
        else
        {
            using var tile = GdiPlusPath.RoundedRectangle(0.5f, 0.5f, 15f, 15f, 3.4f);
            canvas.FillPath(tile, state == HeadsetState.Connected ? ConnectedFill : DisconnectedFill);
            glyph = Color.White;
        }

        // ヘッドホンはタイルの中で少し下寄りに、0.72 倍で置く
        canvas.Translate(8f, 8.3f);
        canvas.Scale(0.72f, 0.72f);
        canvas.Translate(-8f, -8f);
        HeadphonesGlyph.Draw(canvas, glyph);
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
