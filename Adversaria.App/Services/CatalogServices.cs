using Adversaria.Core.Catalog;
using Adversaria.Core.Covers;

namespace Adversaria.App.Services;

/// <summary>The online lookups the add-book flow and the cover picker need.</summary>
public sealed record CatalogServices(IBookSearch Search, ICoverFetcher Covers)
{
    /// <summary>
    /// Builds the real services over one shared <see cref="HttpClient"/>. The Google Books key is
    /// read from <paramref name="googleKey"/> on every request so settings changes apply at once.
    /// </summary>
    public static CatalogServices CreateDefault(Func<string?> googleKey)
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Adversaria/0.1 (personal book library)");
        return new CatalogServices(
            new BookSearchService([
                new GoogleBooksClient(http, googleKey),
                new OpenLibraryClient(http),
            ]),
            new CoverFetcher(http)
        );
    }
}
