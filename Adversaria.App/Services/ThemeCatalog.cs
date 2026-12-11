using Avalonia.Media;

namespace Adversaria.App.Services;

/// <summary>One built-in theme: its stored name, display name and compiled resource file.</summary>
public sealed record ThemeInfo(
    string Name,
    string DisplayName,
    string ResourceFile,
    Color DefaultAccent
);

/// <summary>The fixed list of built-in themes and the accent colors offered in the picker.</summary>
public static class ThemeCatalog
{
    public const string ModernDark = "modern-dark";
    public const string DeveloperIde = "developer-ide";
    public const string LiquidGlass = "liquid-glass";

    public static IReadOnlyList<ThemeInfo> All { get; } =
    [
        new(ModernDark, "modern / dark", "ModernDark.axaml", Color.Parse("#cf8a5f")),
        new(DeveloperIde, "developer / ide", "DeveloperIde.axaml", Color.Parse("#b98cce")),
        new(LiquidGlass, "liquid glass", "LiquidGlass.axaml", Color.Parse("#ff9466")),
    ];

    public static IReadOnlyList<string> AccentOptions { get; } =
    ["#cf8a5f", "#5a9e8f", "#8a7bd1", "#c9a227", "#b98cce", "#ff9466"];

    /// <summary>Returns the named theme, or modern-dark when the name is unknown.</summary>
    public static ThemeInfo Find(string name) => All.FirstOrDefault(t => t.Name == name) ?? All[0];
}
