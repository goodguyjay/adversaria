using Adversaria.App.Services;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>One theme card on the themes page, previewed in that theme's own palette.</summary>
public sealed partial class ThemeChoiceViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial bool IsActive { get; set; }

    [ObservableProperty]
    public partial IBrush Accent { get; set; }

    /// <summary>Creates the card. <paramref name="pick"/> runs when it is clicked.</summary>
    public ThemeChoiceViewModel(
        ThemeInfo info,
        ThemePalette palette,
        IBrush accent,
        Action<ThemeInfo> pick
    )
    {
        Info = info;
        Palette = palette;
        Accent = accent;
        SelectCommand = new RelayCommand(() => pick(info));
    }

    public ThemeInfo Info { get; }
    public ThemePalette Palette { get; }
    public string Name => Info.Name;
    public string DisplayName => Info.DisplayName;
    public IRelayCommand SelectCommand { get; }
}

/// <summary>One accent color swatch.</summary>
public sealed partial class AccentChoiceViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial bool IsActive { get; set; }

    /// <summary>Creates the swatch; <paramref name="pick"/> receives the color as <c>#rrggbb</c>.</summary>
    public AccentChoiceViewModel(string hex, Action<string> pick)
    {
        Hex = hex;
        Brush = new SolidColorBrush(Color.Parse(hex));
        SelectCommand = new RelayCommand(() => pick(hex));
    }

    public string Hex { get; }
    public IBrush Brush { get; }
    public IRelayCommand SelectCommand { get; }
}

/// <summary>The themes page: pick one of the three built-in themes and an accent color.</summary>
public sealed class ThemesViewModel : ViewModelBase
{
    private readonly WorkspaceService _workspaces;
    private readonly IThemeApplier _themes;

    /// <summary>Builds the choices from the catalog and marks the ones saved in the workspace.</summary>
    public ThemesViewModel(WorkspaceService workspaces, IThemeApplier themes)
    {
        _workspaces = workspaces;
        _themes = themes;
        var accent = new SolidColorBrush(Color.Parse(CurrentAccent));
        Themes = ThemeCatalog
            .All.Select(info => new ThemeChoiceViewModel(
                info,
                ThemePalette.Load(info),
                accent,
                SelectTheme
            ))
            .ToList();
        Accents = ThemeCatalog
            .AccentOptions.Select(hex => new AccentChoiceViewModel(hex, SelectAccent))
            .ToList();
        Refresh();
    }

    public IReadOnlyList<ThemeChoiceViewModel> Themes { get; }
    public IReadOnlyList<AccentChoiceViewModel> Accents { get; }

    /// <summary>The theme currently saved in the workspace (modern-dark when the name is unknown).</summary>
    public string CurrentTheme => ThemeCatalog.Find(_workspaces.Current?.State.Theme ?? "").Name;

    /// <summary>The accent color currently saved in the workspace.</summary>
    public string CurrentAccent =>
        _workspaces.Current?.State.AccentColor is { Length: > 0 } hex && Color.TryParse(hex, out _)
            ? hex
            : ThemeCatalog.Find(CurrentTheme).DefaultAccent.ToHex();

    /// <summary>Switches to a theme (using its own default accent), applies it and saves.</summary>
    private void SelectTheme(ThemeInfo info)
    {
        if (_workspaces.Current is not { } workspace)
            return;

        workspace.State.Theme = info.Name;
        workspace.State.AccentColor = info.DefaultAccent.ToHex();
        _themes.Apply(info.Name, workspace.State.AccentColor);
        _workspaces.RequestSave();
        Refresh();
    }

    /// <summary>Recolors the accent of the current theme, applies it and saves.</summary>
    private void SelectAccent(string hex)
    {
        if (_workspaces.Current is not { } workspace)
            return;

        workspace.State.AccentColor = hex;
        _themes.Apply(CurrentTheme, hex);
        _workspaces.RequestSave();
        Refresh();
    }

    /// <summary>Updates which theme and swatch are marked active, and the accent shown in the previews.</summary>
    private void Refresh()
    {
        var accent = new SolidColorBrush(Color.Parse(CurrentAccent));
        foreach (var theme in Themes)
        {
            theme.IsActive = theme.Name == CurrentTheme;
            theme.Accent = theme.IsActive ? accent : new SolidColorBrush(theme.Info.DefaultAccent);
        }

        foreach (var swatch in Accents)
            swatch.IsActive = string.Equals(
                swatch.Hex,
                CurrentAccent,
                StringComparison.OrdinalIgnoreCase
            );
    }
}
