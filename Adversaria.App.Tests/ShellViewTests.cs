using Adversaria.App.Services;
using Adversaria.App.Tests.Support;
using Adversaria.App.Views;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;

namespace Adversaria.App.Tests;

public sealed class ShellViewTests
{
    /// <summary>Builds a shown main window around a host, with the real theme service.</summary>
    private static (AppHost Host, MainWindow Window) Show(Action<AppHost>? arrange = null)
    {
        var themes = new ThemeService();
        themes.Apply(ThemeCatalog.ModernDark, "#cf8a5f");
        var host = new AppHost(themes: themes);
        var window = new MainWindow
        {
            DataContext = host.Shell,
            Width = 1280,
            Height = 820,
        };
        arrange?.Invoke(host);
        window.Show();
        return (host, window);
    }

    /// <summary>Returns every visible text block's text in the window.</summary>
    private static List<string> VisibleTexts(Window window) =>
        [
            .. window
                .GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text))
                .Select(t => t.Text!),
        ];

    /// <summary>Without a workspace the welcome card is shown and the sidebar is not.</summary>
    [AvaloniaFact]
    public void NoWorkspace_ShowsWelcomeCard()
    {
        var (host, window) = Show();
        using var _ = host;

        Screenshots.Capture(window, "welcome");

        var texts = VisibleTexts(window);
        Assert.Contains("adversaria", texts);
        Assert.DoesNotContain("library", texts);
        Assert.Contains(
            window.GetVisualDescendants().OfType<Button>(),
            b => b.IsEffectivelyVisible && Equals(b.Content, "new workspace…")
        );
    }

    /// <summary>With a workspace the sidebar shows the greeting and navigation.</summary>
    [AvaloniaFact]
    public void Workspace_ShowsSidebarWithGreetingAndNav()
    {
        var (host, window) = Show();
        using var _ = host;
        host.Open(host.WriteWorkspace("a.adversaria"));

        Screenshots.Capture(window, "shell");

        var texts = VisibleTexts(window);
        Assert.Contains(host.Shell.GreetingText, texts);
        Assert.Contains("library", texts);
        Assert.Contains("graph", texts);
        Assert.Contains("themes", texts);
        Assert.DoesNotContain("authors", texts);
    }

    /// <summary>The settings dialog appears over the shell with its fields and disabled buttons.</summary>
    [AvaloniaFact]
    public void Settings_ShowsFieldsAndDisabledExportButtons()
    {
        var (host, window) = Show();
        using var _ = host;
        host.Open(host.WriteWorkspace("a.adversaria"));

        host.Shell.OpenSettingsCommand.Execute(null);
        Screenshots.Capture(window, "settings");

        var dialog = window.GetVisualDescendants().OfType<SettingsDialog>().Single();
        Assert.True(dialog.IsEffectivelyVisible);
        var disabled = dialog
            .GetVisualDescendants()
            .OfType<Button>()
            .Where(b => !b.IsEnabled)
            .Select(b => b.Content)
            .ToList();
        Assert.Equal(
            new object[] { "export workspace", "import workspace", "export to markdown" },
            disabled
        );
    }

    /// <summary>Collapsing the sidebar hides labels and narrows the column.</summary>
    [AvaloniaFact]
    public void CollapsedSidebar_HidesLabels()
    {
        var (host, window) = Show();
        using var _ = host;
        host.Open(host.WriteWorkspace("a.adversaria"));

        host.Shell.ToggleSidebarCommand.Execute(null);
        Screenshots.Capture(window, "shell-collapsed");

        var sidebar = window
            .GetVisualDescendants()
            .OfType<Border>()
            .First(b => b.Name == "Sidebar");
        var texts = sidebar
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible)
            .Select(t => t.Text)
            .ToList();
        Assert.DoesNotContain("library", texts);
        Assert.Contains(host.Shell.Initial, texts);
        Assert.Equal(72, sidebar.Bounds.Width);
    }
}
