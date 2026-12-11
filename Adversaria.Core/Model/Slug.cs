using System.Globalization;
using System.Text;

namespace Adversaria.Core.Model;

/// <summary>Creates the lowercase, hyphenated slug ids used as author keys.</summary>
public static class Slug
{
    /// <summary>
    /// Turns a name into a slug: diacritics stripped, lowercase, runs of non-alphanumerics
    /// collapsed to a single hyphen. A name with no usable characters becomes "unknown".
    /// </summary>
    public static string From(string name)
    {
        var builder = new StringBuilder();
        var pendingHyphen = false;
        foreach (var c in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsLetterOrDigit(c))
            {
                if (pendingHyphen && builder.Length > 0)
                    builder.Append('-');
                builder.Append(char.ToLowerInvariant(c));
                pendingHyphen = false;
            }
            else
            {
                pendingHyphen = true;
            }
        }

        return builder.Length == 0 ? "unknown" : builder.ToString();
    }
}
