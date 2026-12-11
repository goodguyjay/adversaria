using Adversaria.App.Services;
using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.App.Views;
using Adversaria.Core.Storage;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.VisualTree;
using NSubstitute;

namespace Adversaria.App.Tests;

public sealed class ThemeTests
{
    /// <summary>Loads a theme's compiled resource dictionary.</summary>
    private static ResourceDictionary Load(ThemeInfo info) =>
        (ResourceDictionary)
            new ResourceInclude(new Uri("avares://Adversaria.App/"))
            {
                Source = new Uri($"avares://Adversaria.App/Themes/{info.ResourceFile}"),
            }.Loaded;

    /// <summary>Reads a brush resource from the running application.</summary>
    private static IBrush? AppBrush(string key) =>
        Application.Current!.TryGetResource(
            key,
            Application.Current.ActualThemeVariant,
            out var value
        )
            ? value as IBrush
            : null;

    /// <summary>The catalog offers exactly the three documented themes, and unknown names fall back.</summary>
    [Fact]
    public void Catalog_HasTheThreeBuiltInThemes()
    {
        Assert.Equal(
            ["modern-dark", "developer-ide", "liquid-glass"],
            ThemeCatalog.All.Select(t => t.Name)
        );
        Assert.Equal("modern-dark", ThemeCatalog.Find("nope").Name);
        Assert.Equal("liquid-glass", ThemeCatalog.Find("liquid-glass").Name);
        Assert.All(ThemeCatalog.AccentOptions, hex => Assert.True(Color.TryParse(hex, out _)));
    }

    /// <summary>Every theme defines exactly the same set of resource keys, so no view ever lacks one.</summary>
    [AvaloniaFact]
    public void AllThemes_DefineTheSameKeys()
    {
        var reference = Load(ThemeCatalog.All[0]).Keys.Select(k => k.ToString()!).Order().ToList();

        foreach (var theme in ThemeCatalog.All.Skip(1))
        {
            var keys = Load(theme).Keys.Select(k => k.ToString()!).Order().ToList();
            Assert.Equal(reference, keys);
        }
    }

    /// <summary>Applying a theme swaps the palette. Applying again replaces rather than stacks dictionaries.</summary>
    [AvaloniaFact]
    public void ThemeService_SwitchesPalettesWithoutStacking()
    {
        var service = new ThemeService();
        var merged = Application.Current!.Resources.MergedDictionaries;

        service.Apply("modern-dark", "#cf8a5f");
        var modern = ((SolidColorBrush)AppBrush("SidebarBrush")!).Color;
        var count = merged.Count;
        service.Apply("developer-ide", "#b98cce");
        var ide = ((SolidColorBrush)AppBrush("SidebarBrush")!).Color;
        service.Apply("liquid-glass", "#ff9466");
        var glass = ((SolidColorBrush)AppBrush("SidebarBrush")!).Color;
        service.Apply("modern-dark", "#cf8a5f");

        Assert.NotEqual(modern, ide);
        Assert.NotEqual(ide, glass);
        Assert.True(glass.A < 255);
        Assert.Equal(count, merged.Count);
        Assert.IsType<LinearGradientBrush>(Load(ThemeCatalog.All[2])["BgBrush"]);
    }

    /// <summary>The accent color overrides the accent brushes, and a bad value falls back to the theme's.</summary>
    [AvaloniaFact]
    public void ThemeService_AppliesTheAccent()
    {
        var service = new ThemeService();

        service.Apply("modern-dark", "#5a9e8f");
        Assert.Equal(Color.Parse("#5a9e8f"), ((SolidColorBrush)AppBrush("AccentBrush")!).Color);
        Assert.Equal(0.15, ((SolidColorBrush)AppBrush("AccentSoftBrush")!).Opacity, 3);

        service.Apply("developer-ide", "not a colour");
        Assert.Equal(Color.Parse("#b98cce"), ((SolidColorBrush)AppBrush("AccentBrush")!).Color);

        service.Apply("no-such-theme", "#c9a227");
        Assert.Equal(Color.Parse("#c9a227"), ((SolidColorBrush)AppBrush("AccentBrush")!).Color);
    }

    /// <summary>Developer/IDE uses monospaced headings and square corners, glass uses translucent panels.</summary>
    [AvaloniaFact]
    public void Themes_HaveTheirOwnCharacter()
    {
        var modern = ThemePalette.Load(ThemeCatalog.Find("modern-dark"));
        var ide = ThemePalette.Load(ThemeCatalog.Find("developer-ide"));
        var glass = ThemePalette.Load(ThemeCatalog.Find("liquid-glass"));

        Assert.Equal("IBM Plex Mono", ide.TitleFont.Name);
        Assert.Equal("Selawik", modern.TitleFont.Name);
        Assert.Equal(4, ide.ControlRadius.TopLeft);
        Assert.Equal(8, modern.ControlRadius.TopLeft);
        Assert.True(glass.ControlRadius.TopLeft > modern.ControlRadius.TopLeft);
        Assert.True(((SolidColorBrush)glass.Card).Color.A < 255);
        Assert.Equal(255, ((SolidColorBrush)modern.Card).Color.A);
    }

    /// <summary>The page lists every theme with the saved one marked.</summary>
    [AvaloniaFact]
    public void ThemesPage_MarksTheSavedTheme()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("a.adversaria", w => w.State.Theme = "developer-ide"));

        var page = new ThemesViewModel(host.Workspaces, host.Themes);

        Assert.Equal(
            ["modern-dark", "developer-ide", "liquid-glass"],
            page.Themes.Select(t => t.Name)
        );
        Assert.Equal(["developer-ide"], page.Themes.Where(t => t.IsActive).Select(t => t.Name));
        Assert.Equal("developer-ide", page.CurrentTheme);
    }

    /// <summary>An unknown saved theme shows modern-dark as active; an invalid accent uses the theme default.</summary>
    [AvaloniaFact]
    public void ThemesPage_FallsBackForUnknownValues()
    {
        using var host = new AppHost();
        host.Open(
            host.WriteWorkspace(
                "a.adversaria",
                w =>
                {
                    w.State.Theme = "future-theme";
                    w.State.AccentColor = "banana";
                }
            )
        );

        var page = new ThemesViewModel(host.Workspaces, host.Themes);

        Assert.Equal("modern-dark", page.CurrentTheme);
        Assert.Equal("#cf8a5f", page.CurrentAccent);
        Assert.True(page.Themes[0].IsActive);
    }

    /// <summary>Choosing a theme applies it with its default accent and persists the name only.</summary>
    [AvaloniaFact]
    public void SelectTheme_AppliesAndPersists()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace("a.adversaria");
        host.Open(path);
        var page = new ThemesViewModel(host.Workspaces, host.Themes);

        page.Themes[2].SelectCommand.Execute(null);
        host.Workspaces.Flush();

        host.Themes.Received().Apply("liquid-glass", "#ff9466");
        Assert.True(page.Themes[2].IsActive);
        Assert.False(page.Themes[0].IsActive);
        var saved = Workspace.Open(path).State;
        Assert.Equal("liquid-glass", saved.Theme);
        Assert.Equal("#ff9466", saved.AccentColor);
    }

    /// <summary>Choosing an accent keeps the theme, applies the color and persists it.</summary>
    [AvaloniaFact]
    public void SelectAccent_AppliesAndPersists()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace("a.adversaria", w => w.State.Theme = "developer-ide");
        host.Open(path);
        var page = new ThemesViewModel(host.Workspaces, host.Themes);

        page.Accents.Single(a => a.Hex == "#5a9e8f").SelectCommand.Execute(null);
        host.Workspaces.Flush();

        host.Themes.Received().Apply("developer-ide", "#5a9e8f");
        Assert.True(page.Accents.Single(a => a.Hex == "#5a9e8f").IsActive);
        Assert.Single(page.Accents, a => a.IsActive);
        var saved = Workspace.Open(path).State;
        Assert.Equal("developer-ide", saved.Theme);
        Assert.Equal("#5a9e8f", saved.AccentColor);
    }

    /// <summary>Opening a workspace applies its saved theme and accent.</summary>
    [Fact]
    public void Shell_AppliesTheSavedTheme()
    {
        using var host = new AppHost();

        host.Open(
            host.WriteWorkspace(
                "a.adversaria",
                w =>
                {
                    w.State.Theme = "liquid-glass";
                    w.State.AccentColor = "#8a7bd1";
                }
            )
        );

        host.Themes.Received().Apply("liquid-glass", "#8a7bd1");
    }

    /// <summary>
    /// Regression: with the glass backdrop in the visual tree, replacing a page (and switching themes
    /// underneath it) must still show the new page.
    /// </summary>
    [AvaloniaFact]
    public void GlassBackdrop_DoesNotBreakNavigationOrThemeSwitching()
    {
        var themes = new ThemeService();
        using var host = new AppHost(themes: themes);
        var window = new MainWindow
        {
            DataContext = host.Shell,
            Width = 1280,
            Height = 900,
        };
        window.Show();
        host.Open(
            host.WriteWorkspace(
                "a.adversaria",
                w =>
                {
                    SampleLibrary.Fill(w);
                    w.State.Theme = "liquid-glass";
                }
            )
        );

        host.Shell.ShowGraphSectionCommand.Execute(null);
        ((GraphViewModel)host.Shell.CurrentPage!).Select("author:franz-kafka");
        window.UpdateLayout();
        host.Shell.ShowThemes();
        window.UpdateLayout();
        window.UpdateLayout();
        Assert.NotEmpty(window.GetVisualDescendants().OfType<ThemesView>());

        host.Shell.OpenSettingsCommand.Execute(null);
        window.UpdateLayout();
        themes.Apply("modern-dark", "#cf8a5f");
        themes.Apply("liquid-glass", "#ff9466");
        themes.Apply("developer-ide", "#b98cce");
        host.Shell.CloseSettingsCommand.Execute(null);
        host.Shell.ShowBook("b_crime");
        window.UpdateLayout();

        Assert.NotEmpty(window.GetVisualDescendants().OfType<BookDetailView>());
    }

    /// <summary>The same screens render in every theme. Screenshots are saved when requested.</summary>
    [AvaloniaTheory]
    [InlineData("modern-dark")]
    [InlineData("developer-ide")]
    [InlineData("liquid-glass")]
    public void EveryTheme_RendersTheMainScreens(string theme)
    {
        var themes = new ThemeService();
        using var host = new AppHost(themes: themes);
        var window = new MainWindow
        {
            DataContext = host.Shell,
            Width = 1280,
            Height = 900,
        };
        window.Show();
        host.Open(
            host.WriteWorkspace(
                "a.adversaria",
                w =>
                {
                    SampleLibrary.Fill(w);
                    w.SetCover("b_crime", SampleLibrary.WebpCover(tint: 120));
                    w.State.Theme = theme;
                    w.State.AccentColor = ThemeCatalog.Find(theme).DefaultAccent.ToHex();
                    w.State.UserName = "Jay";
                    w.Library.Books[0].Annotations =
                    [
                        new Adversaria.Core.Model.Annotation
                        {
                            Id = "a_1",
                            Title = "Raskolnikov's rationalization",
                            Label = "insight",
                            Page = "82",
                            CreatedAt = new DateTime(2026, 10, 3, 12, 0, 0, DateTimeKind.Utc),
                            Note = "He rationalizes the crime before he even commits it.",
                            Replies =
                            [
                                new Adversaria.Core.Model.Reply
                                {
                                    Id = "r_1",
                                    Label = "note",
                                    Text = "Ties into Porfiry.",
                                    CreatedAt = new DateTime(
                                        2026,
                                        10,
                                        4,
                                        12,
                                        0,
                                        0,
                                        DateTimeKind.Utc
                                    ),
                                },
                            ],
                        },
                    ];
                }
            )
        );

        Screenshots.Capture(window, $"{theme}-library");
        host.Shell.ShowBook("b_crime");
        var detail = (BookDetailViewModel)host.Shell.CurrentPage!;
        Screenshots.Capture(window, $"{theme}-book");
        detail.Annotations!.Items[0].OpenCommand.Execute(null);
        Screenshots.Capture(window, $"{theme}-modal");
        detail.Annotations.CloseModal();
        host.Shell.ShowGraphSectionCommand.Execute(null);
        ((GraphViewModel)host.Shell.CurrentPage!).Select("author:fyodor-dostoevsky");
        Screenshots.SettleGraph(window);
        Screenshots.Capture(window, $"{theme}-graph");
        host.Shell.ShowThemes();
        Screenshots.Capture(window, $"{theme}-themes");
        host.Shell.OpenSettingsCommand.Execute(null);
        Screenshots.Capture(window, $"{theme}-settings");

        Assert.NotEmpty(window.GetVisualDescendants().OfType<SettingsDialog>());
    }
}
