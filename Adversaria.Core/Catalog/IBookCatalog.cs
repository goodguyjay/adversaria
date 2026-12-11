namespace Adversaria.Core.Catalog;

/// <summary>A single online source of book metadata (Google Books, Open Library).</summary>
public interface IBookCatalog
{
    /// <summary>The name shown in messages, e.g. "Open Library".</summary>
    string Name { get; }

    /// <summary>
    /// Searches by free text, or by ISBN when the query is one. Throws
    /// <see cref="CatalogException"/> when the source is unavailable.
    /// </summary>
    Task<IReadOnlyList<BookSearchResult>> SearchAsync(string query, CancellationToken cancellation);
}

/// <summary>The merged outcome of searching every catalog, plus a message per unavailable catalog.</summary>
public sealed record BookSearchOutcome(
    IReadOnlyList<BookSearchResult> Results,
    IReadOnlyList<string> Warnings
);

/// <summary>Searches all catalogs and merges the results.</summary>
public interface IBookSearch
{
    /// <summary>Searches every catalog; one catalog failing only adds a warning.</summary>
    Task<BookSearchOutcome> SearchAsync(string query, CancellationToken cancellation = default);
}

/// <summary>Thrown when a catalog cannot be used (rate limit, outage, bad response).</summary>
public sealed class CatalogException : Exception
{
    /// <summary>Creates the exception with a message.</summary>
    public CatalogException(string message)
        : base(message) { }

    /// <summary>Creates the exception with a message and the underlying error.</summary>
    public CatalogException(string message, Exception inner)
        : base(message, inner) { }
}
