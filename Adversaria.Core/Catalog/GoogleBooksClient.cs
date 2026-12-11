using System.Text.Json;

namespace Adversaria.Core.Catalog;

/// <summary>
/// Google Books. Google's shared keyless quota is frequently exhausted, so an optional personal
/// API key can be supplied; without one the client still tries, and reports a clear message when
/// the quota blocks it.
/// </summary>
public sealed class GoogleBooksClient : IBookCatalog
{
    private const string Source = "Google Books";

    private readonly HttpClient _http;
    private readonly Func<string?> _apiKey;
    private readonly string _baseUrl;

    /// <summary>Creates the client; the key is read for every request so it can change at runtime.</summary>
    public GoogleBooksClient(
        HttpClient http,
        Func<string?>? apiKey = null,
        string baseUrl = "https://www.googleapis.com/books/v1"
    )
    {
        _http = http;
        _apiKey = apiKey ?? (() => null);
        _baseUrl = baseUrl.TrimEnd('/');
    }

    public string Name => Source;

    /// <summary>Searches volumes, using an <c>isbn:</c> query when the text is an ISBN.</summary>
    public async Task<IReadOnlyList<BookSearchResult>> SearchAsync(
        string query,
        CancellationToken cancellation
    )
    {
        var q = Isbn.TryNormalize(query, out var isbn) ? "isbn:" + isbn : query;
        var url = $"{_baseUrl}/volumes?q={Uri.EscapeDataString(q)}&maxResults=10&printType=books";
        if (_apiKey() is { Length: > 0 } key)
            url += "&key=" + Uri.EscapeDataString(key);

        var message = string.IsNullOrEmpty(_apiKey())
            ? "Google Books refused the request (its shared quota is used up); add your own API key in settings to use it"
            : "Google Books refused the request; check the API key in settings";
        using var document = await CatalogHttp
            .GetJsonAsync(_http, new Uri(url), Name, cancellation, rateLimitMessage: message)
            .ConfigureAwait(false);

        return document
            .RootElement.Items("items")
            .Select(item => item.Obj("volumeInfo"))
            .Where(info => info.Str("title").Length > 0)
            .Select(Parse)
            .ToList();
    }

    /// <summary>Maps one <c>volumeInfo</c> object to a result.</summary>
    private static BookSearchResult Parse(JsonElement info)
    {
        var identifiers = info.Items("industryIdentifiers").ToList();
        var isbn = identifiers
            .Where(i => i.Str("type") is "ISBN_13" or "ISBN_10")
            .OrderByDescending(i => i.Str("type"))
            .Select(i => Isbn.TryNormalize(i.Str("identifier"), out var n) ? n : null)
            .FirstOrDefault(n => n is not null);

        var styles = info.Strs("categories")
            .SelectMany(c => c.Split('/'))
            .Select(c => c.Trim().ToLowerInvariant())
            .Where(c => c.Length > 0 && c != "general")
            .Distinct()
            .Take(3)
            .ToList();

        var links = info.Obj("imageLinks");
        var cover = new[] { "extraLarge", "large", "medium", "small", "thumbnail" }
            .Select(size => links.Str(size))
            .FirstOrDefault(u => u.Length > 0);

        return new BookSearchResult
        {
            Title = info.Str("title"),
            Authors = info.Strs("authors").ToList(),
            Publisher = info.Str("publisher"),
            Year = CatalogHttp.YearOf(info.Str("publishedDate")),
            Isbn13 = isbn,
            Styles = styles,
            CoverUrls = cover is null ? [] : [ImproveCoverUrl(cover)],
            Sources = [Source],
        };
    }

    /// <summary>Forces https, drops the page-curl effect and asks for a larger zoom.</summary>
    private static string ImproveCoverUrl(string url) =>
        url.Replace("http://", "https://", StringComparison.Ordinal)
            .Replace("&edge=curl", "", StringComparison.Ordinal)
            .Replace("zoom=1", "zoom=2", StringComparison.Ordinal);
}
