using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Adversaria.App.Tests.Support;

/// <summary>Renders windows headlessly so tests can assert on pixels and optionally save PNGs.</summary>
public static class Screenshots
{
    /// <summary>Environment variable naming a folder to write PNGs into; unset means don't write.</summary>
    public const string DirectoryVariable = "ADVERSARIA_SCREENSHOTS";

    /// <summary>Lets any graph canvas in the window run its physics and camera to rest before a capture.</summary>
    public static void SettleGraph(Window window)
    {
        window.UpdateLayout();
        foreach (
            var canvas in window
                .GetVisualDescendants()
                .OfType<Adversaria.App.Controls.GraphCanvas>()
        )
        {
            for (var i = 0; i < 400; i++)
                canvas.Tick(1 / 60.0);
        }
    }

    /// <summary>Lays the window out, renders one frame and optionally saves it as <c>name.png</c>.</summary>
    public static void Capture(Window window, string name)
    {
        // Two passes: views created by the first pass (items, templates) need their own layout.
        for (var pass = 0; pass < 2; pass++)
        {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        if (Environment.GetEnvironmentVariable(DirectoryVariable) is not { Length: > 0 } directory)
            return;
        Directory.CreateDirectory(directory);
        using var file = File.Create(Path.Combine(directory, name + ".png"));
        frame.Save(file, PngBitmapEncoderOptions.Default);
    }
}
