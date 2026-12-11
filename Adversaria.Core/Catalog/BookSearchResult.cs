namespace Adversaria.Core.Catalog;

/// <summary>One candidate edition returned by a book catalog, ready to prefill the add-book form.</summary>
public sealed record BookSearchResult
{
    public string Title { get; init; } = "";
    public IReadOnlyList<string> Authors { get; init; } = [];
    public string Publisher { get; init; } = "";
    public int? Year { get; init; }
    public string? Isbn13 { get; init; }

    /// <summary>The translator credited for this edition, when the source states one.</summary>
    public string? Translator { get; init; }

    /// <summary>The original language, only when a source states it ("translated from the Russian").</summary>
    public string? OriginalLanguage { get; init; }

    /// <summary>Suggested style tags (lowercase).</summary>
    public IReadOnlyList<string> Styles { get; init; } = [];

    /// <summary>Candidate cover image URLs, best first.</summary>
    public IReadOnlyList<string> CoverUrls { get; init; } = [];

    /// <summary>The catalogs that returned this edition.</summary>
    public IReadOnlyList<string> Sources { get; init; } = [];

    public string Author => Authors.Count > 0 ? Authors[0] : "";
    public string? CoverUrl => CoverUrls.Count > 0 ? CoverUrls[0] : null;

    /// <summary>
    /// The "edition read" text: "Publisher · trans. Translator", or whichever part is known.
    /// </summary>
    public string Edition
    {
        get
        {
            var parts = new List<string>();
            if (Publisher.Length > 0)
                parts.Add(Publisher);
            if (!string.IsNullOrWhiteSpace(Translator))
                parts.Add("trans. " + Translator);
            return string.Join(" · ", parts);
        }
    }
}
