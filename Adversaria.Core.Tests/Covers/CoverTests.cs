using System.Net;
using Adversaria.Core.Covers;
using Adversaria.Core.Tests.Support;

namespace Adversaria.Core.Tests.Covers;

public sealed class CoverTests
{
    /// <summary>Whether the bytes are a RIFF/WEBP container.</summary>
    private static bool IsWebp(byte[] bytes) =>
        bytes.Length > 12
        && bytes[0] == 'R'
        && bytes[1] == 'I'
        && bytes[2] == 'F'
        && bytes[3] == 'F'
        && bytes[8] == 'W'
        && bytes[9] == 'E'
        && bytes[10] == 'B'
        && bytes[11] == 'P';

    /// <summary>Large images are shrunk to 800px on the long side, keeping the aspect ratio.</summary>
    [Fact]
    public void ToWebp_ShrinksLargeImages()
    {
        var webp = CoverProcessor.ToWebp(Images.Png(2000, 3000));

        Assert.True(IsWebp(webp));
        var info = Images.SizeOf(webp);
        Assert.Equal(533, info.Width);
        Assert.Equal(800, info.Height);
    }

    /// <summary>Wide images are limited by their width.</summary>
    [Fact]
    public void ToWebp_LimitsWideImages()
    {
        var info = Images.SizeOf(CoverProcessor.ToWebp(Images.Jpeg(1600, 400)));

        Assert.Equal(800, info.Width);
        Assert.Equal(200, info.Height);
    }

    /// <summary>Images already within the limit are never enlarged.</summary>
    [Fact]
    public void ToWebp_NeverEnlarges()
    {
        var info = Images.SizeOf(CoverProcessor.ToWebp(Images.Png(200, 300)));

        Assert.Equal(200, info.Width);
        Assert.Equal(300, info.Height);
    }

    /// <summary>Non-image bytes are reported as a cover exception.</summary>
    [Fact]
    public void ToWebp_RejectsGarbage()
    {
        Assert.Throws<CoverException>(() => CoverProcessor.ToWebp([1, 2, 3, 4, 5]));
        Assert.Throws<CoverException>(() => CoverProcessor.ToWebp([]));
    }

    /// <summary>Downloading converts the image to WebP.</summary>
    [Fact]
    public async Task Fetch_DownloadsAndConverts()
    {
        var (http, handler) = StubHandler.Create(_ => StubHandler.Bytes(Images.Jpeg(1200, 1800)));
        var fetcher = new CoverFetcher(http);

        var webp = await fetcher.FetchWebpAsync("https://covers.test/a.jpg");

        Assert.True(IsWebp(webp));
        Assert.Equal(800, Images.SizeOf(webp).Height);
        Assert.Equal("https://covers.test/a.jpg", handler.Requests[0].ToString());
    }

    /// <summary>Failed downloads, bad schemes and non-images all raise cover exceptions.</summary>
    [Fact]
    public async Task Fetch_Failures_AreCoverExceptions()
    {
        var (notFound, _) = StubHandler.Create(_ => StubHandler.Status(HttpStatusCode.NotFound));
        var (html, _) = StubHandler.Create(_ => StubHandler.Bytes("<html></html>"u8.ToArray()));
        var (offline, _) = StubHandler.Create(_ => throw new HttpRequestException("down"));

        var missing = await Assert.ThrowsAsync<CoverException>(() =>
            new CoverFetcher(notFound).FetchWebpAsync("https://x/y.jpg")
        );
        await Assert.ThrowsAsync<CoverException>(() =>
            new CoverFetcher(html).FetchWebpAsync("https://x/y.jpg")
        );
        await Assert.ThrowsAsync<CoverException>(() =>
            new CoverFetcher(offline).FetchWebpAsync("https://x/y.jpg")
        );
        await Assert.ThrowsAsync<CoverException>(() =>
            new CoverFetcher(html).FetchWebpAsync("file:///c:/secret.png")
        );
        await Assert.ThrowsAsync<CoverException>(() =>
            new CoverFetcher(html).FetchWebpAsync("not a url")
        );

        Assert.Contains("404", missing.Message);
    }

    /// <summary>A server announcing an oversized body is refused before reading it.</summary>
    [Fact]
    public async Task Fetch_RefusesOversizedBodies()
    {
        var (http, _) = StubHandler.Create(_ =>
        {
            var response = StubHandler.Bytes([1]);
            response.Content.Headers.ContentLength = CoverFetcher.MaxBytes + 1L;
            return response;
        });

        var ex = await Assert.ThrowsAsync<CoverException>(() =>
            new CoverFetcher(http).FetchWebpAsync("https://x/y.jpg")
        );

        Assert.Contains("too large", ex.Message);
    }

    /// <summary>A local file is converted, and a missing file is a cover exception.</summary>
    [Fact]
    public async Task ReadFile_ConvertsOrFails()
    {
        using var dir = new TestDirectory();
        var path = dir.File("cover.png");
        await File.WriteAllBytesAsync(path, Images.Png(900, 900));
        var fetcher = new CoverFetcher(new HttpClient());

        var webp = await fetcher.ReadWebpAsync(path);

        Assert.True(IsWebp(webp));
        Assert.Equal(800, Images.SizeOf(webp).Width);
        await Assert.ThrowsAsync<CoverException>(() =>
            fetcher.ReadWebpAsync(dir.File("missing.png"))
        );
    }

    /// <summary>
    /// Every EXIF orientation comes out upright. The source is stored 40x20 with a red left half and
    /// a blue right half; the expected size and which colour sits at the top-left of the result follow
    /// from what each orientation tag means.
    /// </summary>
    [Theory]
    [InlineData(1, 40, 20, true)] // as stored
    [InlineData(2, 40, 20, false)] // mirrored horizontally
    [InlineData(3, 40, 20, false)] // rotated 180
    [InlineData(4, 40, 20, true)] // mirrored vertically
    [InlineData(5, 20, 40, true)] // transposed
    [InlineData(6, 20, 40, true)] // rotated 90 clockwise
    [InlineData(7, 20, 40, false)] // transverse
    [InlineData(8, 20, 40, false)] // rotated 90 counter-clockwise
    public void ToWebp_AppliesExifOrientation(
        ushort orientation,
        int width,
        int height,
        bool redAtTopLeft
    )
    {
        var source = Images.WithExifOrientation(Images.RedBlueJpeg(40, 20), orientation);

        var webp = CoverProcessor.ToWebp(source);

        Assert.Equal((width, height), Images.SizeOf(webp));
        var topLeft = Images.PixelAt(webp, width / 4, height / 4);
        var bottomRight = Images.PixelAt(webp, width * 3 / 4, height * 3 / 4);
        Assert.Equal(redAtTopLeft, topLeft.Red > topLeft.Blue);
        Assert.Equal(!redAtTopLeft, bottomRight.Red > bottomRight.Blue);
    }
}
