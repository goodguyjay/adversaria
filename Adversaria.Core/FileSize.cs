using System.Globalization;

namespace Adversaria.Core;

/// <summary>Human-readable file sizes.</summary>
public static class FileSize
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    /// <summary>Formats a byte count as e.g. "512 B", "142 KB" or "1.4 MB" (invariant culture).</summary>
    public static string Format(long bytes)
    {
        var value = (double)Math.Max(bytes, 0);
        var unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        var text =
            unit == 0 || value >= 100
                ? value.ToString("0", CultureInfo.InvariantCulture)
                : value.ToString("0.#", CultureInfo.InvariantCulture);
        return $"{text} {Units[unit]}";
    }
}
