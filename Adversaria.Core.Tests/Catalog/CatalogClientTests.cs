using System.Net;
using Adversaria.Core.Catalog;
using Adversaria.Core.Tests.Support;

namespace Adversaria.Core.Tests.Catalog;

public sealed class CatalogClientTests
{
    /// <summary>An ISBN query goes straight to the Books API and yields the translator credit.</summary>
    [Fact]
    public async Task OpenLibrary_IsbnLookup_ReturnsEditionWithTranslator()
    {
        var (http, handler) = StubHandler.Json(CatalogSamples.OpenLibraryEdition);
        var client = new OpenLibraryClient(http, "https://ol.test");

        var results = await client.SearchAsync("978-0-14-310763-7", CancellationToken.None);

        var edition = Assert.Single(results);
        Assert.Equal("Crime and punishment", edition.Title);
        Assert.Equal("Fiódor Dostoievski", edition.Author);
        Assert.Equal("Penguin Books", edition.Publisher);
        Assert.Equal("Oliver Ready", edition.Translator);
        Assert.Equal("Penguin Books · trans. Oliver Ready", edition.Edition);
        Assert.Equal(2015, edition.Year);
        Assert.Equal("9780143107637", edition.Isbn13);
        Assert.Equal(["https://covers.openlibrary.org/b/id/12775580-L.jpg"], edition.CoverUrls);
        var request = Assert.Single(handler.Requests);
        Assert.Contains("bibkeys=ISBN:9780143107637", request.AbsoluteUri);
        Assert.Contains("jscmd=data", request.AbsoluteUri);
    }

    /// <summary>A text search finds the work's edition and enriches it with the translator.</summary>
    [Fact]
    public async Task OpenLibrary_TextSearch_EnrichesWithByStatement()
    {
        var (http, handler) = StubHandler.Create(request =>
            request.RequestUri!.AbsolutePath.EndsWith("search.json")
                ? StubHandler.Ok(CatalogSamples.OpenLibrarySearch)
                : StubHandler.Ok(CatalogSamples.OpenLibraryLispectorEdition)
        );
        var client = new OpenLibraryClient(http, "https://ol.test");

        var results = await client.SearchAsync("the hour of the star", CancellationToken.None);

        var hit = Assert.Single(results);
        Assert.Equal("The hour of the star", hit.Title);
        Assert.Equal("Clarice Lispector", hit.Author);
        Assert.Equal("New Directions Pub. Corp.", hit.Publisher);
        Assert.Equal("Giovanni Pontiero", hit.Translator);
        Assert.Equal("portuguese", hit.OriginalLanguage);
        Assert.Equal(1992, hit.Year);
        Assert.Equal("9780811211901", hit.Isbn13);
        Assert.Equal(["https://covers.openlibrary.org/b/id/598137-L.jpg"], hit.CoverUrls);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Contains("q=the%20hour%20of%20the%20star", handler.Requests[0].AbsoluteUri);
        Assert.Contains("ISBN:9780811211901", handler.Requests[1].AbsoluteUri);
    }

    /// <summary>If enrichment fails the plain search results are still returned.</summary>
    [Fact]
    public async Task OpenLibrary_EnrichmentFailure_IsTolerated()
    {
        var (http, _) = StubHandler.Create(request =>
            request.RequestUri!.AbsolutePath.EndsWith("search.json")
                ? StubHandler.Ok(CatalogSamples.OpenLibrarySearch)
                : StubHandler.Status(HttpStatusCode.InternalServerError)
        );
        var client = new OpenLibraryClient(http, "https://ol.test");

        var results = await client.SearchAsync("hour of the star", CancellationToken.None);

        var hit = Assert.Single(results);
        Assert.Null(hit.Translator);
        Assert.Equal("The hour of the star", hit.Title);
    }

    /// <summary>Server errors, network errors and garbage bodies all become catalog exceptions.</summary>
    [Fact]
    public async Task OpenLibrary_Failures_BecomeCatalogExceptions()
    {
        var (serverError, _) = StubHandler.Create(_ =>
            StubHandler.Status(HttpStatusCode.ServiceUnavailable)
        );
        var (garbage, _) = StubHandler.Json("<html>not json</html>");
        var (offline, _) = StubHandler.Create(_ => throw new HttpRequestException("no network"));

        var a = await Assert.ThrowsAsync<CatalogException>(() =>
            new OpenLibraryClient(serverError).SearchAsync("x", CancellationToken.None)
        );
        var b = await Assert.ThrowsAsync<CatalogException>(() =>
            new OpenLibraryClient(garbage).SearchAsync("x", CancellationToken.None)
        );
        var c = await Assert.ThrowsAsync<CatalogException>(() =>
            new OpenLibraryClient(offline).SearchAsync("x", CancellationToken.None)
        );

        Assert.Contains("503", a.Message);
        Assert.Contains("unreadable", b.Message);
        Assert.Contains("couldn't reach", c.Message);
    }

    /// <summary>Google volumes are mapped; items without a title are dropped; the cover URL is improved.</summary>
    [Fact]
    public async Task Google_MapsVolumes()
    {
        var (http, handler) = StubHandler.Json(CatalogSamples.GoogleVolumes);
        var client = new GoogleBooksClient(http, () => "secret key", "https://g.test/books/v1");

        var results = await client.SearchAsync("crime and punishment", CancellationToken.None);

        Assert.Equal(2, results.Count);
        var first = results[0];
        Assert.Equal("Crime and Punishment", first.Title);
        Assert.Equal("Fyodor Dostoevsky", first.Author);
        Assert.Equal("Penguin", first.Publisher);
        Assert.Equal(2014, first.Year);
        Assert.Equal("9780143107637", first.Isbn13);
        Assert.Equal(["fiction", "psychological", "classics"], first.Styles);
        Assert.Equal(
            [
                "https://books.google.com/books/content?id=abc&printsec=frontcover&img=1&zoom=2&source=gbs_api",
            ],
            first.CoverUrls
        );
        Assert.Null(results[1].Isbn13);
        Assert.Equal(["Fyodor Dostoevsky", "Someone Else"], results[1].Authors);
        var url = handler.Requests[0].AbsoluteUri;
        Assert.Contains("q=crime%20and%20punishment", url);
        Assert.Contains("key=secret%20key", url);
    }

    /// <summary>An ISBN query is sent as isbn:, and no key is added when none is configured.</summary>
    [Fact]
    public async Task Google_IsbnQuery_UsesIsbnOperator()
    {
        var (http, handler) = StubHandler.Json("{\"totalItems\":0}");
        var client = new GoogleBooksClient(http, baseUrl: "https://g.test/books/v1");

        var results = await client.SearchAsync("0143107631", CancellationToken.None);

        Assert.Empty(results);
        var url = handler.Requests[0].AbsoluteUri;
        Assert.Contains("q=isbn%3A9780143107637", url);
        Assert.DoesNotContain("key=", url);
    }

    /// <summary>Quota and permission errors give an actionable message mentioning settings.</summary>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Google_QuotaErrors_ExplainTheKey(HttpStatusCode status)
    {
        var (http, _) = StubHandler.Create(_ => StubHandler.Status(status));

        var withoutKey = await Assert.ThrowsAsync<CatalogException>(() =>
            new GoogleBooksClient(http).SearchAsync("x", CancellationToken.None)
        );
        var withKey = await Assert.ThrowsAsync<CatalogException>(() =>
            new GoogleBooksClient(http, () => "k").SearchAsync("x", CancellationToken.None)
        );

        Assert.Contains("add your own API key", withoutKey.Message);
        Assert.Contains("check the API key", withKey.Message);
    }
}
