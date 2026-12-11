using Adversaria.App.Chrome;
using Adversaria.App.Controls;
using Adversaria.App.Services;
using Adversaria.App.Tests.Support;
using Adversaria.App.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Adversaria.App.Tests;

public sealed class WindowChromeTests
{
    /// <summary>Shows a main window with an explicit chrome and the real theme service.</summary>
    private static (AppHost Host, MainWindow Window) Show(
        IWindowChrome chrome,
        string theme = ThemeCatalog.ModernDark
    )
    {
        var themes = new ThemeService();
        themes.Apply(theme, ThemeCatalog.Find(theme).DefaultAccent.ToString());
        var host = new AppHost(themes: themes);
        var window = new MainWindow(chrome)
        {
            DataContext = host.Shell,
            Width = 1280,
            Height = 820,
        };
        window.Show();
        window.UpdateLayout();
        return (host, window);
    }

    /// <summary>Finds a named button inside the window's titlebar.</summary>
    private static Button CaptionButton(MainWindow window, string name) =>
        window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == name);

    /// <summary>Windows gets the custom chrome; Linux and anything else keep the system titlebar.</summary>
    [Fact]
    public void Factory_PicksTheChromePerPlatform()
    {
        var windows = WindowChromes.For(ChromePlatform.Windows);
        var linux = WindowChromes.For(ChromePlatform.Linux);
        var other = WindowChromes.For(ChromePlatform.Other);

        Assert.True(windows.HasCustomTitleBar);
        Assert.Equal(ChromePlatform.Windows, windows.Platform);
        Assert.False(linux.HasCustomTitleBar);
        Assert.Equal(ChromePlatform.Linux, linux.Platform);
        Assert.False(other.HasCustomTitleBar);
        Assert.Equal(ChromePlatform.Other, other.Platform);
    }

    /// <summary>The detected platform agrees with the operating system the tests run on.</summary>
    [Fact]
    public void Detection_MatchesTheRunningOperatingSystem()
    {
        var expected =
            OperatingSystem.IsWindows() ? ChromePlatform.Windows
            : OperatingSystem.IsLinux() ? ChromePlatform.Linux
            : ChromePlatform.Other;

        Assert.Equal(expected, WindowChromes.DetectPlatform());
        Assert.Equal(expected, WindowChromes.ForCurrentPlatform().Platform);
    }

    /// <summary>The native chrome builds no titlebar of its own.</summary>
    [Fact]
    public void NativeChrome_BuildsNoTitleBar()
    {
        Assert.Null(WindowChromes.For(ChromePlatform.Linux).CreateTitleBar());
    }

    /// <summary>With the Linux chrome the window keeps the system decorations and shows no titlebar.</summary>
    [AvaloniaFact]
    public void LinuxChrome_LeavesTheSystemTitleBarAlone()
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Linux));
        using var _ = host;

        Assert.False(window.ExtendClientAreaToDecorationsHint);
        Assert.Equal(WindowDecorations.Full, window.WindowDecorations);
        Assert.Empty(window.GetVisualDescendants().OfType<WindowsTitleBar>());
        Assert.Equal(0, window.FindControl<ContentControl>("TitleBarHost")!.Bounds.Height);
        Assert.Equal(ChromePlatform.Linux, window.WindowChrome.Platform);
    }

    /// <summary>With the Windows chrome the client area extends over a themed titlebar with three caption buttons.</summary>
    [AvaloniaFact]
    public void WindowsChrome_ReplacesTheSystemTitleBar()
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Windows));
        using var _ = host;

        Assert.True(window.ExtendClientAreaToDecorationsHint);
        Assert.Equal(WindowDecorations.BorderOnly, window.WindowDecorations);
        Assert.Single(window.GetVisualDescendants().OfType<WindowsTitleBar>());
        Assert.Equal(
            WindowDecorationsElementRole.MinimizeButton,
            WindowDecorationProperties.GetElementRole(CaptionButton(window, "MinimizeButton"))
        );
        Assert.Equal(
            WindowDecorationsElementRole.MaximizeButton,
            WindowDecorationProperties.GetElementRole(CaptionButton(window, "MaximizeButton"))
        );
        Assert.Equal(
            WindowDecorationsElementRole.CloseButton,
            WindowDecorationProperties.GetElementRole(CaptionButton(window, "CloseButton"))
        );
        var bar = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Bar");
        Assert.Equal(
            WindowDecorationsElementRole.TitleBar,
            WindowDecorationProperties.GetElementRole(bar)
        );
    }

    /// <summary>The titlebar shows the window title.</summary>
    [AvaloniaFact]
    public void TitleBar_ShowsTheWindowTitle()
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Windows));
        using var _ = host;

        window.Title = "adversaria — test";
        window.UpdateLayout();

        var title = window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(t => t.Name == "TitleText");
        Assert.Equal("adversaria — test", title.Text);
    }

    /// <summary>The titlebar takes its height, colors and shape from the active theme, so each theme looks different.</summary>
    [AvaloniaTheory]
    [InlineData("modern-dark", 40, 38, 6)]
    [InlineData("developer-ide", 34, 46, 0)]
    [InlineData("liquid-glass", 44, 32, 16)]
    public void TitleBar_AdaptsToTheTheme(
        string theme,
        double height,
        double buttonWidth,
        double radius
    )
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Windows), theme);
        using var _ = host;

        var bar = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Bar");
        var close = CaptionButton(window, "CloseButton");
        Screenshots.Capture(window, $"{theme}-titlebar");

        Assert.Equal(height, bar.Bounds.Height);
        Assert.Equal(buttonWidth, close.Bounds.Width);
        Assert.Equal(radius, close.CornerRadius.TopLeft);
        Assert.True(Application.Current!.TryGetResource("TitleBarBrush", null, out var brush));
        Assert.Same(brush, bar.Background);
    }

    /// <summary>Switching themes at runtime restyles an already open titlebar.</summary>
    [AvaloniaFact]
    public void TitleBar_FollowsThemeSwitches()
    {
        var themes = new ThemeService();
        themes.Apply(ThemeCatalog.ModernDark, "#cf8a5f");
        using var host = new AppHost(themes: themes);
        var window = new MainWindow(WindowChromes.For(ChromePlatform.Windows))
        {
            DataContext = host.Shell,
        };
        window.Show();
        window.UpdateLayout();
        var bar = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Bar");
        Assert.Equal(40, bar.Bounds.Height);

        themes.Apply(ThemeCatalog.DeveloperIde, "#b98cce");
        window.UpdateLayout();

        Assert.Equal(34, bar.Bounds.Height);
        Assert.Equal(Color.Parse("#242428"), ((SolidColorBrush)bar.Background!).Color);
    }

    /// <summary>The maximize button toggles between maximized and normal and swaps its glyph.</summary>
    [AvaloniaFact]
    public void MaximizeButton_TogglesTheWindowState()
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Windows));
        using var _ = host;
        var maximize = CaptionButton(window, "MaximizeButton");
        var glyph = maximize.GetVisualDescendants().OfType<CaptionGlyph>().Single();
        Assert.Equal(CaptionGlyphKind.Maximize, glyph.Kind);

        maximize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(WindowState.Maximized, window.WindowState);
        Assert.Equal(CaptionGlyphKind.Restore, glyph.Kind);

        maximize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(WindowState.Normal, window.WindowState);
        Assert.Equal(CaptionGlyphKind.Maximize, glyph.Kind);
    }

    /// <summary>The title sits at the left, next to the app glyph, in every theme.</summary>
    [AvaloniaTheory]
    [InlineData("modern-dark")]
    [InlineData("developer-ide")]
    [InlineData("liquid-glass")]
    public void TitleBar_PutsTheTitleOnTheLeft(string theme)
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Windows), theme);
        using var _ = host;

        var title = window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(t => t.Name == "TitleText");
        var x = title.TranslatePoint(new Point(0, 0), window)!.Value.X;

        Assert.True(title.IsEffectivelyVisible);
        Assert.InRange(x, 20, 80);
    }

    /// <summary>The app glyph and the title are centered on the bar's middle line.</summary>
    [AvaloniaTheory]
    [InlineData("modern-dark")]
    [InlineData("developer-ide")]
    [InlineData("liquid-glass")]
    public void TitleBar_CentersGlyphAndTitleVertically(string theme)
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Windows), theme);
        using var _ = host;
        var bar = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Bar");

        double MiddleOf(Control control) =>
            control.TranslatePoint(new Point(0, control.Bounds.Height / 2), window)!.Value.Y;

        var title = window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(t => t.Name == "TitleText");
        var icon = bar.GetVisualDescendants().OfType<Adversaria.App.Controls.Icon>().First();

        Assert.InRange(MiddleOf(title), bar.Bounds.Height / 2 - 1, bar.Bounds.Height / 2 + 1);
        Assert.InRange(MiddleOf(icon), bar.Bounds.Height / 2 - 1, bar.Bounds.Height / 2 + 1);
    }

    /// <summary>
    /// The titlebar tells the window its real height so the draggable / double-click area matches
    /// the bar drawn on screen, whatever the theme.
    /// </summary>
    [AvaloniaTheory]
    [InlineData("modern-dark", 40)]
    [InlineData("developer-ide", 34)]
    [InlineData("liquid-glass", 44)]
    public void TitleBar_PublishesItsHeightToTheWindow(string theme, double height)
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Windows), theme);
        using var _ = host;

        Assert.Equal(height, window.ExtendClientAreaTitleBarHeightHint);
    }

    /// <summary>The published height follows a theme switch.</summary>
    [AvaloniaFact]
    public void TitleBarHeightHint_FollowsThemeSwitches()
    {
        var themes = new ThemeService();
        themes.Apply(ThemeCatalog.ModernDark, "#cf8a5f");
        using var host = new AppHost(themes: themes);
        var window = new MainWindow(WindowChromes.For(ChromePlatform.Windows))
        {
            DataContext = host.Shell,
        };
        window.Show();
        window.UpdateLayout();

        themes.Apply(ThemeCatalog.DeveloperIde, "#b98cce");
        window.UpdateLayout();

        Assert.Equal(34, window.ExtendClientAreaTitleBarHeightHint);
    }

    /// <summary>Caption glyphs draw something for every kind (no kind is silently blank).</summary>
    [AvaloniaTheory]
    [InlineData(CaptionGlyphKind.Minimize)]
    [InlineData(CaptionGlyphKind.Maximize)]
    [InlineData(CaptionGlyphKind.Restore)]
    [InlineData(CaptionGlyphKind.Close)]
    public void CaptionGlyph_DrawsInkForEveryKind(CaptionGlyphKind kind)
    {
        var glyph = new CaptionGlyph { Kind = kind, Stroke = Brushes.White };
        var host = new Window
        {
            Width = 40,
            Height = 40,
            Background = Brushes.Black,
            Content = new Border
            {
                Child = glyph,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        host.Show();
        Screenshots.Capture(host, $"glyph-{kind}");

        Assert.Equal(new Size(10, 10), glyph.Bounds.Size);
        Assert.True(BrightRows(host).Count > 0);
    }

    /// <summary>The minimize line is a single, fully lit pixel row: sharp rather than smeared over two.</summary>
    [AvaloniaFact]
    public void CaptionGlyph_MinimizeIsOneSharpPixelRow()
    {
        var glyph = new CaptionGlyph { Kind = CaptionGlyphKind.Minimize, Stroke = Brushes.White };
        var host = new Window
        {
            Width = 40,
            Height = 40,
            Background = Brushes.Black,
            Content = new Border
            {
                Child = glyph,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        host.Show();
        Screenshots.Capture(host, "glyph-minimize-sharp");

        var rows = BrightRows(host);

        Assert.Single(rows);
        Assert.Equal(10, rows.Single().Value);
    }

    /// <summary>Returns, per pixel row, how many fully bright pixels the window's rendered frame has.</summary>
    private static Dictionary<int, int> BrightRows(Window window)
    {
        var frame = window.CaptureRenderedFrame()!;
        using var buffer = frame.Lock();
        var bytes = new byte[buffer.RowBytes * buffer.Size.Height];
        System.Runtime.InteropServices.Marshal.Copy(buffer.Address, bytes, 0, bytes.Length);
        var rows = new Dictionary<int, int>();
        for (var y = 0; y < buffer.Size.Height; y++)
        for (var x = 0; x < buffer.Size.Width; x++)
        {
            var offset = y * buffer.RowBytes + x * 4;
            if (bytes[offset] > 250 && bytes[offset + 1] > 250 && bytes[offset + 2] > 250)
                rows[y] = rows.GetValueOrDefault(y) + 1;
        }
        return rows;
    }

    /// <summary>The minimize button minimizes and the close button closes the window.</summary>
    [AvaloniaFact]
    public void MinimizeAndClose_ActOnTheWindow()
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Windows));
        using var _ = host;
        var closed = false;
        window.Closed += (_, _) => closed = true;

        CaptionButton(window, "MinimizeButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(WindowState.Minimized, window.WindowState);

        window.WindowState = WindowState.Normal;
        CaptionButton(window, "CloseButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(closed);
    }

    /// <summary>Full screen hides the custom titlebar and leaving it brings it back.</summary>
    [AvaloniaFact]
    public void FullScreen_HidesTheTitleBar()
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Windows));
        using var _ = host;
        var hostControl = window.FindControl<ContentControl>("TitleBarHost")!;
        Assert.True(hostControl.IsVisible);

        window.WindowState = WindowState.FullScreen;
        Assert.False(hostControl.IsVisible);

        window.WindowState = WindowState.Normal;
        Assert.True(hostControl.IsVisible);
    }

    /// <summary>The page area starts right below the titlebar rather than underneath it.</summary>
    [AvaloniaFact]
    public void PageContent_SitsBelowTheTitleBar()
    {
        var (host, window) = Show(WindowChromes.For(ChromePlatform.Windows));
        using var _ = host;
        host.Open(host.WriteWorkspace("a.adversaria"));
        window.UpdateLayout();

        var sidebar = window
            .GetVisualDescendants()
            .OfType<Border>()
            .Single(b => b.Name == "Sidebar");
        var topOfSidebar = sidebar.TranslatePoint(new Point(0, 0), window)!.Value.Y;

        Assert.True(topOfSidebar >= 40);
    }
}
