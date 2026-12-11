namespace Adversaria.Core.Model;

/// <summary>Free-text search over a book's annotations.</summary>
public static class AnnotationSearch
{
    /// <summary>
    /// Returns whether every whitespace-separated term of <paramref name="query"/> appears
    /// (case-insensitively) in the annotation's title, label, note, quote, page, or in any reply's
    /// label or text. An empty query matches everything.
    /// </summary>
    public static bool Matches(Annotation annotation, string? query)
    {
        var terms = (query ?? "").Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        if (terms.Length == 0)
            return true;

        var fields = new List<string>
        {
            annotation.Title,
            annotation.Label,
            annotation.Note,
            annotation.Quote,
            annotation.Page,
        };
        foreach (var reply in annotation.Replies)
        {
            fields.Add(reply.Label);
            fields.Add(reply.Text);
        }

        return terms.All(term =>
            fields.Any(field => field.Contains(term, StringComparison.CurrentCultureIgnoreCase))
        );
    }

    /// <summary>
    /// Returns the labels used in a library, most used first (ties alphabetical), for suggestions.
    /// </summary>
    public static IReadOnlyList<string> UsedLabels(Library library) =>
        library
            .Books.SelectMany(b => b.Annotations)
            .Select(a => a.Label.Trim())
            .Where(l => l.Length > 0)
            .GroupBy(l => l, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Key)
            .ToList();
}
