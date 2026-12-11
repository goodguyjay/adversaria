using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;

namespace Adversaria.App.Services;

/// <summary>Applies a built-in theme and accent color to the running application.</summary>
public interface IThemeApplier
{
    /// <summary>Switches to the named theme and recolors the accent.</summary>
    void Apply(string themeName, string accentColor);
}

/// <summary>
/// Swaps the compiled theme resource dictionary of the running <see cref="Application"/> and
/// overrides the accent brushes. Themes are referenced by name only.
/// </summary>
public sealed class ThemeService : IThemeApplier
{
    private ResourceDictionary? _current;

    /// <summary>Loads the theme named <paramref name="themeName"/> (falling back to modern-dark).</summary>
    public void Apply(string themeName, string accentColor)
    {
        if (Application.Current is not { } app)
            return;

        var theme = Load(ThemeCatalog.Find(themeName).ResourceFile);
        var accent = Color.TryParse(accentColor, out var parsed)
            ? parsed
            : ThemeCatalog.Find(themeName).DefaultAccent;
        theme["AccentColor"] = accent;
        theme["AccentBrush"] = new SolidColorBrush(accent);
        theme["AccentSoftBrush"] = new SolidColorBrush(accent, 0.15);
        theme["AccentHoverBrush"] = new SolidColorBrush(Lighten(accent, 0.12));

        var merged = app.Resources.MergedDictionaries;
        if (_current is not null)
            merged.Remove(_current);
        merged.Add(theme);
        _current = theme;
    }

    /// <summary>Loads a theme dictionary from the application's compiled resources.</summary>
    private static ResourceDictionary Load(string resourceFile)
    {
        var include = new ResourceInclude(new Uri("avares://Adversaria.App/"))
        {
            Source = new Uri($"avares://Adversaria.App/Themes/{resourceFile}"),
        };
        return (ResourceDictionary)include.Loaded;
    }

    /// <summary>Mixes a color towards white by the given fraction.</summary>
    private static Color Lighten(Color color, double fraction) =>
        Color.FromRgb(
            (byte)(color.R + (255 - color.R) * fraction),
            (byte)(color.G + (255 - color.G) * fraction),
            (byte)(color.B + (255 - color.B) * fraction)
        );
}
