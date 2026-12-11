using System.Text.Json;

namespace Adversaria.Core.Catalog;

/// <summary>
/// Open Library: no key needed. Free-text searches find works and their best edition; every
/// edition with an ISBN is then enriched through the Books API, whose <c>by_statement</c> is the
/// most reliable source of a translator credit.
/// </summary>
public sealed class OpenLibraryClient : IBookCatalog
{
    private const string SearchFields =
        "key,title,author_name,first_publish_year,cover_i,editions,editions.key,editions.title,"
        + "editions.publisher,editions.isbn,editions.language,editions.publish_year,editions.cover_i";

    private readonly HttpClient _http;
    private readonly string _baseUrl;

    /// <summary>Creates the client; <paramref name="baseUrl"/> is overridable for tests.</summary>
    public OpenLibraryClient(HttpClient http, string baseUrl = "https://openlibrary.org")
    {
        _http = http;
        _baseUrl = baseUrl.TrimEnd('/');
    }

    public string Name => "Open Library";

    /// <summary>Looks an ISBN up directly, or searches works and enriches the editions found.</summary>
    public async Task<IReadOnlyList<BookSearchResult>> SearchAsync(
        string query,
        CancellationToken cancellation
    )
    {
        if (Isbn.TryNormalize(query, out var isbn))
        {
            var byIsbn = await FetchEditionsAsync([isbn], cancellation).ConfigureAwait(false);
            return byIsbn.Values.ToList();
        }

        var uri = new Uri(
            $"{_baseUrl}/search.json?q={Uri.EscapeDataString(query)}&limit=8&fields={SearchFields}"
        );
        using var document = await CatalogHttp
            .GetJsonAsync(_http, uri, Name, cancellation)
            .ConfigureAwait(false);

        var results = document.RootElement.Items("docs").Select(ParseSearchDoc).ToList();

        try
        {
            var enrichment = await FetchEditionsAsync(
                    results.Select(r => r.Isbn13).OfType<string>().ToList(),
                    cancellation
                )
                .ConfigureAwait(false);
            return results
                .Select(r =>
                    r.Isbn13 is not null && enrichment.TryGetValue(r.Isbn13, out var extra)
                        ? Enrich(r, extra)
                        : r
                )
                .ToList();
        }
        catch (CatalogException)
        {
            // Enrichment is a bonus; the plain search results are still useful.
            return results;
        }
    }

    /// <summary>Fetches full edition records for the given ISBN-13s, keyed by ISBN-13.</summary>
    private async Task<Dictionary<string, BookSearchResult>> FetchEditionsAsync(
        IReadOnlyList<string> isbns,
        CancellationToken cancellation
    )
    {
        var found = new Dictionary<string, BookSearchResult>();
        if (isbns.Count == 0)
            return found;

        var keys = string.Join(",", isbns.Select(i => "ISBN:" + i));
        var uri = new Uri($"{_baseUrl}/api/books?bibkeys={keys}&jscmd=data&format=json");
        using var document = await CatalogHttp
            .GetJsonAsync(_http, uri, Name, cancellation)
            .ConfigureAwait(false);

        if (document.RootElement.ValueKind != JsonValueKind.Object)
            return found;

        foreach (var property in document.RootElement.EnumerateObject())
        {
            var isbn = property.Name.StartsWith("ISBN:", StringComparison.Ordinal)
                ? property.Name[5..]
                : property.Name;
            found[isbn] = ParseEdition(isbn, property.Value);
        }

        return found;
    }

    /// <summary>Maps one Books API record (<c>jscmd=data</c>) to a result.</summary>
    private static BookSearchResult ParseEdition(string isbn, JsonElement edition)
    {
        var (translator, language) = TranslatorCredit.Parse(edition.Str("by_statement"));
        var cover = edition.Obj("cover");
        var coverUrls = new[] { cover.Str("large"), cover.Str("medium") }
            .Where(u => u.Length > 0)
            .ToList();

        return new BookSearchResult
        {
            Title = edition.Str("title"),
            Authors = edition
                .Items("authors")
                .Select(a => a.Str("name"))
                .Where(n => n.Length > 0)
                .ToList(),
            Publisher =
                edition
                    .Items("publishers")
                    .Select(p => p.Str("name"))
                    .FirstOrDefault(n => n.Length > 0)
                ?? "",
            Year = CatalogHttp.YearOf(edition.Str("publish_date")),
            Isbn13 = isbn,
            Translator = translator,
            OriginalLanguage = language,
            CoverUrls = coverUrls,
            Sources = [OpenLibrarySource],
        };
    }

    private const string OpenLibrarySource = "Open Library";

    /// <summary>Maps one <c>search.json</c> doc (a work with its best edition) to a result.</summary>
    private static BookSearchResult ParseSearchDoc(JsonElement doc)
    {
        var edition = doc.Obj("editions").Items("docs").FirstOrDefault();
        var isbn = edition
            .Strs("isbn")
            .Select(i => Isbn.TryNormalize(i, out var normalized) ? normalized : null)
            .FirstOrDefault(i => i is not null);
        var coverId = edition.Num("cover_i") ?? doc.Num("cover_i");
        var title = edition.Str("title");

        return new BookSearchResult
        {
            Title = title.Length > 0 ? title : doc.Str("title"),
            Authors = doc.Strs("author_name").ToList(),
            Publisher = edition.Strs("publisher").FirstOrDefault() ?? "",
            Year =
                edition.Ints("publish_year").Cast<int?>().FirstOrDefault()
                ?? (int?)doc.Num("first_publish_year"),
            Isbn13 = isbn,
            CoverUrls = coverId is { } id
                ? [$"https://covers.openlibrary.org/b/id/{id}-L.jpg"]
                : [],
            Sources = [OpenLibrarySource],
        };
    }

    /// <summary>Layers the translator, publisher and cover of a full edition record onto a search hit.</summary>
    private static BookSearchResult Enrich(BookSearchResult hit, BookSearchResult edition) =>
        hit with
        {
            Publisher = hit.Publisher.Length > 0 ? hit.Publisher : edition.Publisher,
            Translator = edition.Translator ?? hit.Translator,
            OriginalLanguage = edition.OriginalLanguage ?? hit.OriginalLanguage,
            Year = hit.Year ?? edition.Year,
            CoverUrls = hit.CoverUrls.Concat(edition.CoverUrls).Distinct().ToList(),
        };
}
