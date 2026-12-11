using SkiaSharp;

namespace Adversaria.Core.Covers;

/// <summary>Thrown when bytes are not a usable image, or a cover could not be downloaded.</summary>
public sealed class CoverException : Exception
{
    /// <summary>Creates the exception with a message.</summary>
    public CoverException(string message)
        : base(message) { }

    /// <summary>Creates the exception with a message and the underlying error.</summary>
    public CoverException(string message, Exception inner)
        : base(message, inner) { }
}

/// <summary>Turns any supported image into the stored cover format: at most 800px, WebP.</summary>
public static class CoverProcessor
{
    public const int MaxSide = 800;
    public const int Quality = 80;

    /// <summary>
    /// Decodes an image, applies its EXIF orientation, shrinks it so neither side exceeds
    /// <see cref="MaxSide"/> (never enlarging) and re-encodes it as lossy WebP.
    /// </summary>
    public static byte[] ToWebp(byte[] data)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(data));
        using var decoded = codec is null ? null : SKBitmap.Decode(codec);
        if (codec is null || decoded is null)
            throw new CoverException("that file isn't an image adversaria can read");

        using var oriented = ApplyOrientation(decoded, codec.EncodedOrigin);
        using var sized = Shrink(oriented);
        using var image = SKImage.FromBitmap(sized);
        using var encoded =
            image.Encode(SKEncodedImageFormat.Webp, Quality)
            ?? throw new CoverException("couldn't encode the cover as WebP");
        return encoded.ToArray();
    }

    /// <summary>Returns the bitmap scaled down to fit <see cref="MaxSide"/>, or a copy if it already fits.</summary>
    private static SKBitmap Shrink(SKBitmap source)
    {
        var scale = Math.Min(1.0, (double)MaxSide / Math.Max(source.Width, source.Height));
        if (scale >= 1)
            return source.Copy();

        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        return source.Resize(
                new SKImageInfo(width, height),
                new SKSamplingOptions(SKCubicResampler.Mitchell)
            ) ?? throw new CoverException("couldn't resize the cover");
    }

    /// <summary>
    /// Returns a copy of the bitmap rotated/mirrored so it displays upright, following the EXIF
    /// orientation the file declares (SkiaSharp decodes pixels as stored).
    /// </summary>
    private static SKBitmap ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
            return source.Copy();

        var transposes =
            origin
            is SKEncodedOrigin.LeftTop
                or SKEncodedOrigin.RightTop
                or SKEncodedOrigin.RightBottom
                or SKEncodedOrigin.LeftBottom;
        var target = new SKBitmap(
            transposes ? source.Height : source.Width,
            transposes ? source.Width : source.Height
        );
        using var canvas = new SKCanvas(target);
        canvas.SetMatrix(OrientationMatrix(origin, source.Width, source.Height));
        canvas.DrawBitmap(source, 0, 0);
        return target;
    }

    /// <summary>The matrix that maps stored pixels to upright pixels for an EXIF orientation.</summary>
    private static SKMatrix OrientationMatrix(SKEncodedOrigin origin, int width, int height) =>
        origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),
            _ => SKMatrix.Identity,
        };
}
