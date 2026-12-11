using Adversaria.App.Services;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;

namespace Adversaria.App.Tests;

public sealed class ReadabilityTests
{
    /// <summary>Loads a theme's compiled resource dictionary.</summary>
    private static ResourceDictionary Load(string themeName) =>
        (ResourceDictionary)
            new ResourceInclude(new Uri("avares://Adversaria.App/"))
            {
                Source = new Uri(
                    $"avares://Adversaria.App/Themes/{ThemeCatalog.Find(themeName).ResourceFile}"
                ),
            }.Loaded;

    /// <summary>Reads a solid brush colour from a theme.</summary>
    private static Color Brush(ResourceDictionary theme, string key) =>
        ((ISolidColorBrush)theme[key]!).Color;

    /// <summary>Relative luminance of a colour, per WCAG.</summary>
    private static double Luminance(Color c)
    {
        static double Channel(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }

    /// <summary>WCAG contrast ratio between two opaque colours.</summary>
    private static double Contrast(Color a, Color b)
    {
        var (hi, lo) = (Math.Max(Luminance(a), Luminance(b)), Math.Min(Luminance(a), Luminance(b)));
        return (hi + 0.05) / (lo + 0.05);
    }

    /// <summary>Composites a translucent colour over an opaque backdrop.</summary>
    private static Color Over(Color top, Color back)
    {
        var a = top.A / 255.0;
        return Color.FromRgb(
            (byte)(top.R * a + back.R * (1 - a)),
            (byte)(top.G * a + back.G * (1 - a)),
            (byte)(top.B * a + back.B * (1 - a))
        );
    }

    /// <summary>Dialog text stays readable in every theme, even over the lightest possible backdrop.</summary>
    [AvaloniaTheory]
    [InlineData("modern-dark")]
    [InlineData("developer-ide")]
    [InlineData("liquid-glass")]
    public void DialogText_HasStrongContrast(string themeName)
    {
        var theme = Load(themeName);
        var dialog = Over(Brush(theme, "DialogBrush"), Colors.White);

        Assert.True(Contrast(Brush(theme, "TextBrush"), dialog) >= 7, "primary text");
        Assert.True(Contrast(Brush(theme, "TextSoftBrush"), dialog) >= 7, "soft text");
        Assert.True(Contrast(Brush(theme, "TextMutedBrush"), dialog) >= 4.5, "muted text");
        Assert.True(
            Contrast(Brush(theme, "TextDimBrush"), dialog) >= 4.5,
            "dim text (field labels)"
        );
    }

    /// <summary>The liquid-glass dialog is nearly opaque and dark, instead of the washed-out grey it used to be.</summary>
    [AvaloniaFact]
    public void GlassDialog_IsDarkAndNearlyOpaque()
    {
        var dialog = Brush(Load("liquid-glass"), "DialogBrush");

        Assert.True(dialog.A >= 0xD0);
        Assert.True(Luminance(dialog) < 0.02);
    }

    /// <summary>Developer/IDE highlights the active nav item with a weight its mono font really has.</summary>
    [AvaloniaTheory]
    [InlineData("modern-dark", FontWeight.SemiBold)]
    [InlineData("developer-ide", FontWeight.Medium)]
    [InlineData("liquid-glass", FontWeight.SemiBold)]
    public void ActiveNavWeight_MatchesTheThemesFonts(string themeName, FontWeight expected)
    {
        Assert.Equal(expected, (FontWeight)Load(themeName)["NavActiveWeight"]!);
    }
}
