using Adversaria.App.Services;
using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.App.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using SkiaSharp;

namespace Adversaria.App.Tests;

public sealed class CenteringTests
{
    /// <summary>Shows the library (or graph) page in a themed window.</summary>
    private static (AppHost Host, MainWindow Window) Show(
        string theme = "modern-dark",
        bool graph = false
    )
    {
        var themes = new ThemeService();
        var host = new AppHost(themes: themes);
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
                    w.State.Theme = theme;
                }
            )
        );
        if (graph)
            host.Shell.ShowGraphSectionCommand.Execute(null);

        window.UpdateLayout();
        window.UpdateLayout();
        return (host, window);
    }

    /// <summary>Renders the window and returns the frame as a Skia bitmap.</summary>
    private static SKBitmap Frame(Window window)
    {
        Screenshots.Capture(window, "centering-probe");
        using var stream = new MemoryStream();
        window.CaptureRenderedFrame()!.Save(stream, PngBitmapEncoderOptions.Default);
        return SKBitmap.Decode(stream.ToArray());
    }

    /// <summary>
    /// Finds the pixels inside a control (inset a little) that differ from its background and returns
    /// how far the middle of that ink is from the middle of the control, in pixels.
    /// </summary>
    private static (double Dx, double Dy) InkOffset(
        Window window,
        Control control,
        double inset = 5
    )
    {
        using var frame = Frame(window);
        var origin = control.TranslatePoint(default, window)!.Value;
        var left = (int)Math.Round(origin.X + inset);
        var top = (int)Math.Round(origin.Y + inset);
        var right = (int)Math.Round(origin.X + control.Bounds.Width - inset);
        var bottom = (int)Math.Round(origin.Y + control.Bounds.Height - inset);
        var background = frame.GetPixel(left, top);
        int minX = int.MaxValue,
            minY = int.MaxValue,
            maxX = -1,
            maxY = -1;
        for (var y = top; y < bottom; y++)
        for (var x = left; x < right; x++)
        {
            var p = frame.GetPixel(x, y);
            var distance =
                Math.Abs(p.Red - background.Red)
                + Math.Abs(p.Green - background.Green)
                + Math.Abs(p.Blue - background.Blue);
            if (distance < 60)
                continue;

            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);
        }

        Assert.True(maxX >= 0, "no ink found inside the control");
        return (
            (minX + maxX + 1) / 2.0 - (left + right) / 2.0,
            (minY + maxY + 1) / 2.0 - (top + bottom) / 2.0
        );
    }

    /// <summary>The collapse toggle's chevron sits in the middle of its circle.</summary>
    [AvaloniaFact]
    public void CollapseToggle_IconIsCentered()
    {
        var (host, window) = Show();
        using var _ = host;
        var toggle = window
            .GetVisualDescendants()
            .OfType<Button>()
            .First(b => b.Name == "CollapseToggle");
        toggle.Classes.Set("revealed", true);
        window.UpdateLayout();

        var (dx, dy) = InkOffset(window, toggle);

        Assert.InRange(dx, -1.01, 1.01);
        Assert.InRange(dy, -1.01, 1.01);
    }

    /// <summary>The settings button's icon sits in the middle of the button.</summary>
    [AvaloniaFact]
    public void SettingsButton_IconIsCentered()
    {
        var (host, window) = Show();
        using var _ = host;
        var button = window
            .GetVisualDescendants()
            .OfType<Button>()
            .First(b =>
                b.Classes.Contains("icon")
                && b.GetVisualAncestors().OfType<Border>().Any(x => x.Name == "Sidebar")
            );

        var (dx, dy) = InkOffset(window, button);

        Assert.InRange(dx, -1.01, 1.01);
        Assert.InRange(dy, -1.01, 1.01);
    }

    /// <summary>The settings button sits in the sidebar footer, level with the workspace size, on every page.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SettingsButton_SitsBesideTheWorkspaceSize(bool graph)
    {
        var (host, window) = Show(graph: graph);
        using var _ = host;
        var sidebar = window
            .GetVisualDescendants()
            .OfType<Border>()
            .First(b => b.Name == "Sidebar");
        var button = window
            .GetVisualDescendants()
            .OfType<Button>()
            .First(b => b.Name == "SettingsButton");
        var size = sidebar
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .First(t => t.Text == host.Shell.StorageText);

        var buttonBox = new Rect(button.TranslatePoint(default, window)!.Value, button.Bounds.Size);
        var sizeBox = new Rect(size.TranslatePoint(default, window)!.Value, size.Bounds.Size);
        var sidebarBox = new Rect(
            sidebar.TranslatePoint(default, window)!.Value,
            sidebar.Bounds.Size
        );

        Assert.NotEmpty(host.Shell.StorageText);
        Assert.True(buttonBox.Bottom > sidebarBox.Bottom - 60, "settings is at the bottom");
        Assert.True(sizeBox.Bottom > sidebarBox.Bottom - 60, "size is at the bottom");
        Assert.True(buttonBox.Left > sizeBox.Left, "settings is to the right of the size");
        Assert.InRange((buttonBox.Center.Y) - (sizeBox.Center.Y), -30, 30);
    }

    /// <summary>Placeholder text is vertically centered in the library search box.</summary>
    [AvaloniaFact]
    public void LibrarySearch_PlaceholderIsCentered()
    {
        var (host, window) = Show();
        using var _ = host;
        var box = window
            .GetVisualDescendants()
            .OfType<TextBox>()
            .First(t => t.PlaceholderText == "title or author");

        var (_, dy) = InkOffset(window, box, inset: 3);

        Assert.InRange(dy, -1.5, 1.5);
    }

    /// <summary>Placeholder text is vertically centered in the graph's node search box.</summary>
    [AvaloniaFact]
    public void GraphSearch_PlaceholderIsCentered()
    {
        var (host, window) = Show(graph: true);
        using var _ = host;
        var box = window
            .GetVisualDescendants()
            .OfType<TextBox>()
            .First(t => t.PlaceholderText == "author, nationality or style");

        var (_, dy) = InkOffset(window, box, inset: 3);

        Assert.InRange(dy, -1.5, 1.5);
    }
}
