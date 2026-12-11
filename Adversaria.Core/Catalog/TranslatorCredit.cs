using System.Text.RegularExpressions;

namespace Adversaria.Core.Catalog;

/// <summary>
/// Extracts the translator (and, when stated, the original language) from a statement of
/// responsibility such as Open Library's <c>by_statement</c> field.
/// </summary>
public static partial class TranslatorCredit
{
    /// <summary>Matches a translation credit and captures the translator and language.</summary>
    [GeneratedRegex(
        @"\b(?:translated|translation|trans\.?)\b(?:\s+from\s+(?:the\s+)?(?<lang>\p{L}+))?[^;]*?\bby\s+(?<name>[^;]+?)\s*(?:;|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex Pattern();

    /// <summary>Matches trailing text after a translator's name, such as an introduction credit.</summary>
    [GeneratedRegex(
        @"\s+(?:with|and\s+an?)\s+.*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex Trailing();

    /// <summary>
    /// Parses the statement. Returns a null translator when the statement doesn't credit one;
    /// the language is the lowercase language after "translated from the", if present.
    /// </summary>
    public static (string? Translator, string? OriginalLanguage) Parse(string? statement)
    {
        if (string.IsNullOrWhiteSpace(statement))
            return (null, null);

        var match = Pattern().Match(statement);
        if (!match.Success)
            return (null, null);

        var name = Trailing().Replace(match.Groups["name"].Value, "").Trim().TrimEnd('.', ',', ' ');
        if (name.Length == 0)
            return (null, null);

        var language = match.Groups["lang"].Success
            ? match.Groups["lang"].Value.ToLowerInvariant()
            : null;
        return (name, language);
    }
}
