using System.Globalization;

namespace Adversaria.Core.Model;

/// <summary>Parsing and display of the month-granularity <c>yyyy-MM</c> strings stored on books.</summary>
public static class MonthYear
{
    private static readonly string[] ParseFormats =
    [
        "yyyy-MM",
        "yyyy-M",
        "MMM yyyy",
        "MMMM yyyy",
        "MMM, yyyy",
        "M/yyyy",
        "MM/yyyy",
        "yyyy/MM",
        "yyyy/M",
    ];

    /// <summary>
    /// Parses user input such as "Feb 2026", "february 2026" or "2026-02" into the stored
    /// <c>yyyy-MM</c> form. Blank input is valid and yields null.
    /// </summary>
    public static bool TryParse(string? input, out string? stored)
    {
        stored = null;
        if (string.IsNullOrWhiteSpace(input))
            return true;

        var trimmed = input.Trim();
        if (
            DateTime.TryParseExact(
                trimmed,
                ParseFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date
            )
        )
        {
            stored = date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            return true;
        }

        return false;
    }

    /// <summary>Formats a stored month for display ("Feb 2026"), or an empty string for null.</summary>
    public static string Format(string? stored) =>
        stored is not null
        && DateTime.TryParseExact(
            stored,
            "yyyy-MM",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date
        )
            ? date.ToString("MMM yyyy", CultureInfo.InvariantCulture)
            : stored ?? "";
}
