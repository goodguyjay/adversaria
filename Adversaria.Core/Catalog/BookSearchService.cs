namespace Adversaria.Core.Catalog;

/// <summary>
/// Queries every catalog in parallel and merges editions that are the same book (same ISBN-13,
/// or failing that the same title, first author and publisher). A catalog that fails only adds a
/// warning, so one outage never blocks the other.
/// </summary>
public sealed class BookSearchService : IBookSearch
{
    private const int MaxResults = 10;

    private readonly IReadOnlyList<IBookCatalog> _catalogs;

    /// <summary>Creates the service over the given catalogs, in order of preference.</summary>
    public BookSearchService(IEnumerable<IBookCatalog> catalogs) => _catalogs = catalogs.ToList();

    /// <summary>Searches all catalogs and returns the merged results with any warnings.</summary>
    public async Task<BookSearchOutcome> SearchAsync(
        string query,
        CancellationToken cancellation = default
    )
    {
        var text = query.Trim();
        if (text.Length == 0)
            return new BookSearchOutcome([], []);

        var outcomes = await Task.WhenAll(_catalogs.Select(c => RunAsync(c, text, cancellation)))
            .ConfigureAwait(false);

        var merged = new List<BookSearchResult>();
        foreach (var result in outcomes.SelectMany(o => o.Results))
        {
            var index = merged.FindIndex(m => SameEdition(m, result));
            if (index >= 0)
                merged[index] = Merge(merged[index], result);
            else
                merged.Add(result);
        }

        // Editions confirmed by more than one catalog come first, then the order of preference.
        var ordered = merged
            .Select((r, i) => (Result: r, Index: i))
            .OrderByDescending(x => x.Result.Sources.Count)
            .ThenBy(x => x.Index)
            .Select(x => x.Result)
            .Take(MaxResults)
            .ToList();
        return new BookSearchOutcome(ordered, outcomes.SelectMany(o => o.Warnings).ToList());
    }

    /// <summary>Runs one catalog, turning its failures into a warning.</summary>
    private static async Task<BookSearchOutcome> RunAsync(
        IBookCatalog catalog,
        string query,
        CancellationToken cancellation
    )
    {
        try
        {
            var results = await catalog.SearchAsync(query, cancellation).ConfigureAwait(false);
            return new BookSearchOutcome(results, []);
        }
        catch (CatalogException ex)
        {
            return new BookSearchOutcome([], [ex.Message]);
        }
    }

    /// <summary>Whether two results describe the same edition.</summary>
    private static bool SameEdition(BookSearchResult a, BookSearchResult b)
    {
        if (a.Isbn13 is not null && b.Isbn13 is not null)
            return a.Isbn13 == b.Isbn13;

        return Normalize(a.Title) == Normalize(b.Title)
            && Normalize(a.Author) == Normalize(b.Author)
            && Normalize(a.Publisher) == Normalize(b.Publisher);
    }

    /// <summary>Lowercases and keeps only letters and digits, for fuzzy equality.</summary>
    private static string Normalize(string text) =>
        new(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    /// <summary>Combines two descriptions of one edition, taking the first non-empty value of each field.</summary>
    private static BookSearchResult Merge(BookSearchResult first, BookSearchResult second) =>
        first with
        {
            Title = first.Title.Length > 0 ? first.Title : second.Title,
            Authors = first.Authors.Count > 0 ? first.Authors : second.Authors,
            Publisher = first.Publisher.Length > 0 ? first.Publisher : second.Publisher,
            Year = first.Year ?? second.Year,
            Isbn13 = first.Isbn13 ?? second.Isbn13,
            Translator = first.Translator ?? second.Translator,
            OriginalLanguage = first.OriginalLanguage ?? second.OriginalLanguage,
            Styles = first.Styles.Concat(second.Styles).Distinct().ToList(),
            CoverUrls = first.CoverUrls.Concat(second.CoverUrls).Distinct().ToList(),
            Sources = first.Sources.Concat(second.Sources).Distinct().ToList(),
        };
}
