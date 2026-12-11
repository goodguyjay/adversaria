using Avalonia;
using Avalonia.Media;

namespace Adversaria.App.Services;

/// <summary>Generates the muted gradient shown for a book that has no cover image.</summary>
public static class CoverPalette
{
    /// <summary>Returns a deterministic two-color pair derived from the title.</summary>
    private static (Color Start, Color End) For(string title)
    {
        var hue = StableHash(title) % 360;
        var start = new HsvColor(1, hue, 0.28, 0.36).ToRgb();
        var end = new HsvColor(1, hue, 0.32, 0.17).ToRgb();
        return (start, end);
    }

    /// <summary>Returns a diagonal gradient brush for the title.</summary>
    public static IBrush BrushFor(string title)
    {
        var (start, end) = For(title);
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.2, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.8, 1, RelativeUnit.Relative),
            GradientStops = [new GradientStop(start, 0), new GradientStop(end, 1)],
        };
    }

    /// <summary>A hash that is stable across runs (unlike string.GetHashCode).</summary>
    private static int StableHash(string text)
    {
        unchecked
        {
            var hash = text.ToLowerInvariant().Aggregate(17, (current, c) => current * 31 + c);
            return Math.Abs(hash);
        }
    }
}
