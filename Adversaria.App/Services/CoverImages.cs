using Adversaria.Core.Storage;
using Avalonia.Media.Imaging;

namespace Adversaria.App.Services;

/// <summary>Decodes stored WebP covers into bitmaps sized for the screen.</summary>
public static class CoverImages
{
    /// <summary>
    /// Decodes a book's cover at roughly the requested pixel width, or returns null when the book
    /// has no cover or the stored bytes cannot be decoded.
    /// </summary>
    public static Bitmap? Load(Workspace workspace, string bookId, int pixelWidth)
    {
        if (workspace.GetCover(bookId) is not { } bytes)
            return null;

        try
        {
            using var stream = new MemoryStream(bytes);
            return Bitmap.DecodeToWidth(stream, pixelWidth);
        }
        // Skia surfaces undecodable data as a NullReferenceException rather than a decode error.
        catch (Exception ex)
            when (ex
                    is InvalidOperationException
                        or ArgumentException
                        or IOException
                        or NullReferenceException
            )
        {
            return null;
        }
    }
}
