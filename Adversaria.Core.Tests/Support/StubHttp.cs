using System.Net;
using System.Text;

namespace Adversaria.Core.Tests.Support;

/// <summary>An <see cref="HttpMessageHandler"/> that answers from a function and records requests.</summary>
public sealed class StubHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    /// <summary>Answers every request with <paramref name="respond"/>.</summary>
    public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

    public List<Uri> Requests { get; } = [];

    /// <summary>Records the request and returns the scripted response.</summary>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        Requests.Add(request.RequestUri!);
        return Task.FromResult(_respond(request));
    }

    /// <summary>A client over a handler that always answers 200 with the given JSON.</summary>
    public static (HttpClient Client, StubHandler Handler) Json(string json) =>
        Create(_ => Ok(json));

    /// <summary>Wraps a responder into a client and its handler.</summary>
    public static (HttpClient Client, StubHandler Handler) Create(
        Func<HttpRequestMessage, HttpResponseMessage> respond
    )
    {
        var handler = new StubHandler(respond);
        return (new HttpClient(handler), handler);
    }

    /// <summary>A 200 response with a JSON body.</summary>
    public static HttpResponseMessage Ok(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    /// <summary>A 200 response with a binary body.</summary>
    public static HttpResponseMessage Bytes(byte[] bytes) =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };

    /// <summary>A response with only a status code.</summary>
    public static HttpResponseMessage Status(HttpStatusCode code) => new(code);
}

/// <summary>Canned catalog responses, shaped like the real services' answers.</summary>
public static class CatalogSamples
{
    /// <summary>Open Library Books API (jscmd=data) answer for Penguin's 2015 Crime and Punishment.</summary>
    public const string OpenLibraryEdition = """
        {"ISBN:9780143107637": {
          "url": "http://openlibrary.org/books/OL31039694M/Crime_and_punishment",
          "title": "Crime and punishment",
          "authors": [{"url": "http://openlibrary.org/authors/OL22242A/x", "name": "Fiódor Dostoievski"}],
          "by_statement": "Fyodor Dostoyevsky ; translated with an introduction and notes by Oliver Ready",
          "identifiers": {"isbn_13": ["9780143107637"], "openlibrary": ["OL31039694M"]},
          "publishers": [{"name": "Penguin Books"}],
          "publish_date": "2015",
          "subjects": [{"name": "Fiction"}, {"name": "Psychological fiction"}],
          "cover": {"small": "https://covers.openlibrary.org/b/id/12775580-S.jpg", "large": "https://covers.openlibrary.org/b/id/12775580-L.jpg"}
        }}
        """;

    /// <summary>Open Library search.json answer with an edition per work (Lispector).</summary>
    public const string OpenLibrarySearch = """
        {"numFound": 1, "start": 0, "docs": [{
          "author_name": ["Clarice Lispector"], "cover_i": 650866, "first_publish_year": 1977,
          "key": "/works/OL1002120W", "title": "A Hora da Estrela",
          "editions": {"numFound": 35, "start": 0, "docs": [{
            "key": "/books/OL1550308M", "title": "The hour of the star", "cover_i": 598137,
            "language": ["eng"], "publisher": ["New Directions Pub. Corp."], "publish_year": [1992],
            "isbn": ["0811211908", "9780811211901"]}]}
        }]}
        """;

    /// <summary>Open Library Books API answer for the Lispector edition, with a translator.</summary>
    public const string OpenLibraryLispectorEdition = """
        {"ISBN:9780811211901": {
          "title": "The hour of the star",
          "authors": [{"name": "Clarice Lispector"}],
          "by_statement": "Clarice Lispector ; translated from the Portuguese by Giovanni Pontiero",
          "publishers": [{"name": "New Directions"}],
          "publish_date": "January 1, 1992",
          "cover": {"large": "https://covers.openlibrary.org/b/id/598137-L.jpg"}
        }}
        """;

    /// <summary>Google Books volumes answer for the same Penguin edition.</summary>
    public const string GoogleVolumes = """
        {"kind": "books#volumes", "totalItems": 2, "items": [
          {"volumeInfo": {
            "title": "Crime and Punishment", "authors": ["Fyodor Dostoevsky"], "publisher": "Penguin",
            "publishedDate": "2014-12-02",
            "industryIdentifiers": [{"type": "ISBN_10", "identifier": "0143107631"}, {"type": "ISBN_13", "identifier": "9780143107637"}],
            "categories": ["Fiction / Psychological", "Fiction / Classics"], "language": "en",
            "imageLinks": {"thumbnail": "http://books.google.com/books/content?id=abc&printsec=frontcover&img=1&zoom=1&edge=curl&source=gbs_api"}}},
          {"volumeInfo": {"title": "Crime and Punishment (Annotated)", "authors": ["Fyodor Dostoevsky", "Someone Else"], "publishedDate": "2020",
            "industryIdentifiers": [{"type": "OTHER", "identifier": "PKEY:123"}]}},
          {"volumeInfo": {"subtitle": "no title here"}}
        ]}
        """;
}
