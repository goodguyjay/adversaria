using SkiaSharp;

namespace Adversaria.Core.Tests.Support;

/// <summary>Builds and inspects small test images (the production code only ever sees bytes).</summary>
public static class Images
{
    /// <summary>Encodes a solid-colour PNG.</summary>
    public static byte[] Png(int width, int height) =>
        Encode(Solid(width, height, new SKColor(180, 90, 60)), SKEncodedImageFormat.Png, 100);

    /// <summary>Encodes a solid-colour JPEG.</summary>
    public static byte[] Jpeg(int width, int height) =>
        Encode(Solid(width, height, new SKColor(40, 90, 160)), SKEncodedImageFormat.Jpeg, 90);

    /// <summary>A JPEG whose left half is red and right half is blue, for orientation checks.</summary>
    public static byte[] RedBlueJpeg(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var red = new SKPaint { Color = SKColors.Red };
        using var blue = new SKPaint { Color = SKColors.Blue };
        canvas.DrawRect(0, 0, width / 2f, height, red);
        canvas.DrawRect(width / 2f, 0, width / 2f, height, blue);
        return Encode(bitmap, SKEncodedImageFormat.Jpeg, 95);
    }

    /// <summary>
    /// Inserts an EXIF segment declaring the given orientation (1–8) right after the JPEG's SOI marker.
    /// </summary>
    public static byte[] WithExifOrientation(byte[] jpeg, ushort orientation)
    {
        byte[] exif =
        [
            0xFF,
            0xE1,
            0x00,
            0x22, // APP1, length 34
            (byte)'E',
            (byte)'x',
            (byte)'i',
            (byte)'f',
            0,
            0,
            (byte)'I',
            (byte)'I',
            0x2A,
            0x00,
            0x08,
            0x00,
            0x00,
            0x00, // little-endian TIFF header, IFD at 8
            0x01,
            0x00, // one entry
            0x12,
            0x01,
            0x03,
            0x00,
            0x01,
            0x00,
            0x00,
            0x00,
            (byte)(orientation & 0xFF),
            (byte)(orientation >> 8),
            0x00,
            0x00,
            0x00,
            0x00,
            0x00,
            0x00, // no next IFD
        ];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }

    /// <summary>Reads an image's pixel size from its header.</summary>
    public static (int Width, int Height) SizeOf(byte[] image)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(image));
        return (codec.Info.Width, codec.Info.Height);
    }

    /// <summary>Decodes an image and returns one pixel.</summary>
    public static SKColor PixelAt(byte[] image, int x, int y)
    {
        using var bitmap = SKBitmap.Decode(image);
        return bitmap.GetPixel(x, y);
    }

    /// <summary>Creates a bitmap filled with one colour.</summary>
    public static SKBitmap Solid(int width, int height, SKColor color)
    {
        var bitmap = new SKBitmap(width, height);
        bitmap.Erase(color);
        return bitmap;
    }

    /// <summary>Encodes (and disposes) a bitmap in the given format.</summary>
    public static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format, int quality)
    {
        using (bitmap)
        using (var image = SKImage.FromBitmap(bitmap))
        using (var data = image.Encode(format, quality))
            return data.ToArray();
    }
}
