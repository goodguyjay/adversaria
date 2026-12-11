namespace Adversaria.Core.Covers;

/// <summary>Downloads cover images and converts them to the stored format.</summary>
public interface ICoverFetcher
{
    /// <summary>Downloads an image and returns it processed as a WebP cover.</summary>
    Task<byte[]> FetchWebpAsync(string url, CancellationToken cancellation = default);

    /// <summary>Reads a local image file and returns it processed as a WebP cover.</summary>
    Task<byte[]> ReadWebpAsync(string path, CancellationToken cancellation = default);
}

/// <summary>Default <see cref="ICoverFetcher"/> over an <see cref="HttpClient"/>.</summary>
public sealed class CoverFetcher : ICoverFetcher
{
    public const int MaxBytes = 15 * 1024 * 1024;

    private readonly HttpClient _http;

    /// <summary>Creates the fetcher.</summary>
    public CoverFetcher(HttpClient http) => _http = http;

    /// <summary>Downloads over http(s), refusing anything larger than <see cref="MaxBytes"/>.</summary>
    public async Task<byte[]> FetchWebpAsync(string url, CancellationToken cancellation = default)
    {
        if (
            !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
        )
        {
            throw new CoverException("that isn't a web address");
        }

        try
        {
            using var response = await _http
                .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellation)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new CoverException(
                    $"the cover server answered with status {(int)response.StatusCode}"
                );

            if (response.Content.Headers.ContentLength > MaxBytes)
                throw new CoverException("that image is too large");

            await using var stream = await response
                .Content.ReadAsStreamAsync(cancellation)
                .ConfigureAwait(false);
            return CoverProcessor.ToWebp(
                await ReadLimitedAsync(stream, cancellation).ConfigureAwait(false)
            );
        }
        catch (HttpRequestException ex)
        {
            throw new CoverException("couldn't download the cover", ex);
        }
        catch (TaskCanceledException ex) when (!cancellation.IsCancellationRequested)
        {
            throw new CoverException("the cover took too long to download", ex);
        }
    }

    /// <summary>Reads and converts a local file, refusing anything larger than <see cref="MaxBytes"/>.</summary>
    public async Task<byte[]> ReadWebpAsync(string path, CancellationToken cancellation = default)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            return CoverProcessor.ToWebp(
                await ReadLimitedAsync(stream, cancellation).ConfigureAwait(false)
            );
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new CoverException("couldn't read that file", ex);
        }
    }

    /// <summary>Copies a stream into memory, failing once it exceeds the size cap.</summary>
    private static async Task<byte[]> ReadLimitedAsync(
        Stream stream,
        CancellationToken cancellation
    )
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellation).ConfigureAwait(false)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxBytes)
                throw new CoverException("that image is too large");
        }

        return buffer.ToArray();
    }
}
