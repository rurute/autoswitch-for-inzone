using System.Buffers.Binary;
using AutoSwitch.Core;

namespace AutoSwitch.App;

/// <summary>
/// アプリのアイコン（src/AutoSwitch.App/app.ico）の読み書き（Issue #14）。絵柄はトレイの「接続中」と同じ。
/// 各画像は 32 ビット BGRA の DIB（BITMAPINFOHEADER、高さは 2 倍、下から上、AND マスクは全 0）で入れる。
/// PNG は使わない（読み書きを同じ形にし、テストで読み戻せるようにするため）。
/// app.ico は tools/IconGen がこのクラスで書き出し、commit する。ビルドのたびには作らない。
/// </summary>
internal static class IconFile
{
    /// <summary>app.ico に入れる大きさ（px）。この順で入れる</summary>
    public static readonly int[] Sizes = [16, 20, 24, 32, 40, 48, 64, 256];

    private const int DirectoryHeaderSize = 6;
    private const int DirectoryEntrySize = 16;
    private const int InfoHeaderSize = 40;

    /// <summary>Sizes の順に、トレイの「接続中」の絵を描く</summary>
    public static IReadOnlyList<PixelImage> RenderAppIcon() =>
        Sizes.Select(size => TrayIcons.Render(HeadsetState.Connected, size)).ToList();

    /// <summary>正方形の画像を、渡した順に .ico にする</summary>
    public static byte[] Write(IReadOnlyList<PixelImage> images)
    {
        ArgumentNullException.ThrowIfNull(images);
        if (images.Count == 0 || images.Count > ushort.MaxValue)
        {
            throw new ArgumentException("The number of images is out of range.", nameof(images));
        }

        foreach (var image in images)
        {
            if (image.Width != image.Height || image.Width > 256)
            {
                throw new ArgumentException($"The image must be square and at most 256 px: {image.Width}x{image.Height}.", nameof(images));
            }
        }

        var total = DirectoryHeaderSize + (DirectoryEntrySize * images.Count) + images.Sum(i => ImageSize(i.Width));
        var bytes = new byte[total];
        var span = bytes.AsSpan();
        BinaryPrimitives.WriteUInt16LittleEndian(span[0..], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(span[2..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], (ushort)images.Count);

        var offset = DirectoryHeaderSize + (DirectoryEntrySize * images.Count);
        for (var n = 0; n < images.Count; n++)
        {
            var image = images[n];
            var side = image.Width;
            var size = ImageSize(side);

            var entry = span.Slice(DirectoryHeaderSize + (DirectoryEntrySize * n), DirectoryEntrySize);
            entry[0] = (byte)(side == 256 ? 0 : side);
            entry[1] = (byte)(side == 256 ? 0 : side);
            BinaryPrimitives.WriteUInt16LittleEndian(entry[4..], 1);
            BinaryPrimitives.WriteUInt16LittleEndian(entry[6..], 32);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[8..], (uint)size);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[12..], (uint)offset);

            WriteImage(image, span.Slice(offset, size));
            offset += size;
        }

        return bytes;
    }

    /// <summary>32 ビットの DIB の画像だけを読み、premultiplied の画像で返す。形式が違えば InvalidDataException</summary>
    public static IReadOnlyList<PixelImage> Read(ReadOnlySpan<byte> ico)
    {
        if (ico.Length < DirectoryHeaderSize
            || BinaryPrimitives.ReadUInt16LittleEndian(ico) != 0
            || BinaryPrimitives.ReadUInt16LittleEndian(ico[2..]) != 1)
        {
            throw new InvalidDataException("Not an icon file.");
        }

        var count = BinaryPrimitives.ReadUInt16LittleEndian(ico[4..]);
        if (ico.Length < DirectoryHeaderSize + (DirectoryEntrySize * count))
        {
            throw new InvalidDataException("The icon directory is truncated.");
        }

        var images = new List<PixelImage>(count);
        for (var n = 0; n < count; n++)
        {
            var entry = ico.Slice(DirectoryHeaderSize + (DirectoryEntrySize * n), DirectoryEntrySize);
            var length = BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]);
            var offset = BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);
            if (offset > (uint)ico.Length || length > (uint)ico.Length - offset)
            {
                throw new InvalidDataException($"Image {n} is outside the file.");
            }

            images.Add(ReadImage(ico.Slice((int)offset, (int)length), n));
        }

        return images;
    }

    private static int MaskStride(int side) => (side + 31) / 32 * 4;

    private static int ImageSize(int side) => InfoHeaderSize + (side * side * 4) + (MaskStride(side) * side);

    private static void WriteImage(PixelImage image, Span<byte> target)
    {
        var side = image.Width;
        BinaryPrimitives.WriteInt32LittleEndian(target[0..], InfoHeaderSize);
        BinaryPrimitives.WriteInt32LittleEndian(target[4..], side);
        BinaryPrimitives.WriteInt32LittleEndian(target[8..], side * 2);
        BinaryPrimitives.WriteUInt16LittleEndian(target[12..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(target[14..], 32);
        BinaryPrimitives.WriteInt32LittleEndian(target[20..], (side * side * 4) + (MaskStride(side) * side));

        // DIB は下の行から入れる。.ico の色は premultiplied でないので戻す
        var source = image.Pixels;
        var pixels = target.Slice(InfoHeaderSize, side * side * 4);
        for (var y = 0; y < side; y++)
        {
            var from = source.Slice(y * side * 4, side * 4);
            var to = pixels.Slice((side - 1 - y) * side * 4, side * 4);
            for (var x = 0; x < side * 4; x += 4)
            {
                var a = from[x + 3];
                to[x] = Unpremultiply(from[x], a);
                to[x + 1] = Unpremultiply(from[x + 1], a);
                to[x + 2] = Unpremultiply(from[x + 2], a);
                to[x + 3] = a;
            }
        }

        // AND マスクは全 0（透過はアルファで表す）。target は 0 で始まるので書かない
    }

    private static PixelImage ReadImage(ReadOnlySpan<byte> image, int index)
    {
        if (image.Length < InfoHeaderSize || BinaryPrimitives.ReadInt32LittleEndian(image) != InfoHeaderSize)
        {
            throw new InvalidDataException($"Image {index} is not a DIB (PNG images are not supported).");
        }

        var side = BinaryPrimitives.ReadInt32LittleEndian(image[4..]);
        var height = BinaryPrimitives.ReadInt32LittleEndian(image[8..]);
        var bitCount = BinaryPrimitives.ReadUInt16LittleEndian(image[14..]);
        var compression = BinaryPrimitives.ReadInt32LittleEndian(image[16..]);
        if (side <= 0 || side > 256 || height != side * 2 || bitCount != 32 || compression != 0
            || image.Length < InfoHeaderSize + (side * side * 4))
        {
            throw new InvalidDataException($"Image {index} is not a 32-bit square DIB.");
        }

        var source = image.Slice(InfoHeaderSize, side * side * 4);
        var pixels = new byte[side * side * 4];
        for (var y = 0; y < side; y++)
        {
            var from = source.Slice((side - 1 - y) * side * 4, side * 4);
            var to = pixels.AsSpan(y * side * 4, side * 4);
            for (var x = 0; x < side * 4; x += 4)
            {
                var a = from[x + 3];
                to[x] = Premultiply(from[x], a);
                to[x + 1] = Premultiply(from[x + 1], a);
                to[x + 2] = Premultiply(from[x + 2], a);
                to[x + 3] = a;
            }
        }

        return new PixelImage(side, side, pixels);
    }

    private static byte Unpremultiply(byte value, byte alpha) =>
        alpha == 0 ? (byte)0 : (byte)Math.Min(255, ((value * 255) + (alpha / 2)) / alpha);

    private static byte Premultiply(byte value, byte alpha) =>
        (byte)(((value * alpha) + 127) / 255);
}
