using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;

namespace Adversaria.App.Services;

/// <summary>
/// The handful of brushes, radii and fonts of one theme, read straight from its compiled resource
/// file so the themes page can preview a theme without applying it.
/// </summary>
public sealed record ThemePalette(
    IBrush Backdrop,
    IBrush Card,
    IBrush Line,
    IBrush Text,
    IBrush Muted,
    IBrush Input,
    IBrush OnAccent,
    CornerRadius CardRadius,
    CornerRadius ControlRadius,
    CornerRadius PillRadius,
    FontFamily TitleFont,
    FontFamily ButtonFont
)
{
    /// <summary>Loads the palette of a built-in theme from its resource dictionary.</summary>
    public static ThemePalette Load(ThemeInfo theme)
    {
        var include = new ResourceInclude(new Uri("avares://Adversaria.App/"))
        {
            Source = new Uri($"avares://Adversaria.App/Themes/{theme.ResourceFile}"),
        };
        var dictionary = (ResourceDictionary)include.Loaded;

        return new ThemePalette(
            Get<IBrush>("BgBrush"),
            Get<IBrush>("SurfaceBrush"),
            Get<IBrush>("LineBrush"),
            Get<IBrush>("TextBrush"),
            Get<IBrush>("TextMutedBrush"),
            Get<IBrush>("InputBrush"),
            Get<IBrush>("OnAccentBrush"),
            Get<CornerRadius>("RadiusLg"),
            Get<CornerRadius>("RadiusMd"),
            Get<CornerRadius>("RadiusPill"),
            Get<FontFamily>("TitleFont"),
            Get<FontFamily>("ButtonFont")
        );

        T Get<T>(string key) =>
            dictionary.TryGetResource(key, null, out var value) && value is T typed
                ? typed
                : throw new InvalidOperationException(
                    $"Theme '{theme.Name}' lacks resource '{key}'."
                );
    }
}
