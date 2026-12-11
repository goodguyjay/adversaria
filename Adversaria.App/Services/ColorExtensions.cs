using Avalonia.Media;

namespace Adversaria.App.Services;

/// <summary>Color formatting helpers.</summary>
public static class ColorExtensions
{
    /// <summary>Formats a color as lowercase <c>#rrggbb</c> (alpha is dropped), the form stored in state.json.</summary>
    public static string ToHex(this Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";
}
