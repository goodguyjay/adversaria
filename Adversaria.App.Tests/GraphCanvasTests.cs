using Adversaria.App.Controls;
using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.App.Views;
using Adversaria.Core.Graph;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Adversaria.App.Tests;

public sealed class GraphCanvasTests
{
    /// <summary>Shows the graph page in a window and returns its canvas and view model.</summary>
    private static (
        AppHost Host,
        MainWindow Window,
        GraphCanvas Canvas,
        GraphViewModel Graph
    ) Show()
    {
        var host = new AppHost();
        host.Open(host.WriteWorkspace("lib.adversaria", SampleLibrary.Fill));
        var window = new MainWindow
        {
            DataContext = host.Shell,
            Width = 1280,
            Height = 900,
        };
        window.Show();
        host.Shell.ShowGraphSectionCommand.Execute(null);
        window.UpdateLayout();
        var canvas = window.GetVisualDescendants().OfType<GraphCanvas>().Single();
        return (host, window, canvas, (GraphViewModel)host.Shell.CurrentPage!);
    }

    /// <summary>Runs the animation for a number of simulated frames.</summary>
    private static void Run(GraphCanvas canvas, int frames)
    {
        for (var i = 0; i < frames; i++)
            canvas.Tick(1 / 60.0);
    }

    /// <summary>Where a node currently is, in window coordinates.</summary>
    private static Point InWindow(GraphCanvas canvas, Window window, string id) =>
        canvas.TranslatePoint(canvas.ScreenPositionOf(id), window)!.Value;

    /// <summary>The graph unfolds: positions spread out and the camera follows until everything fits.</summary>
    [AvaloniaFact]
    public void Graph_UnfoldsAndTheCameraFollows()
    {
        var (host, _, canvas, graph) = Show();
        using var _ = host;
        var before = graph.Simulation.Bounds()!.Value;

        Run(canvas, 400);

        var after = graph.Simulation.Bounds()!.Value;
        Assert.True(after.MaxX - after.MinX > (before.MaxX - before.MinX) * 2);
        Assert.True(graph.Simulation.IsSettled);
        foreach (var node in graph.Graph.Nodes)
        {
            var screen = canvas.ScreenPositionOf(node.Id);
            Assert.InRange(screen.X, -1, canvas.Bounds.Width + 1);
            Assert.InRange(screen.Y, -1, canvas.Bounds.Height + 1);
        }

        Assert.False(canvas.IsMoving);
    }

    /// <summary>Moving the mouse over a node highlights it, leaving clears the highlight.</summary>
    [AvaloniaFact]
    public void Hover_HighlightsTheNodeUnderThePointer()
    {
        var (host, window, canvas, _) = Show();
        using var _ = host;
        Run(canvas, 400);
        var node = "author:franz-kafka";
        var spot = InWindow(canvas, window, node);

        window.MouseMove(spot);
        Assert.Equal(node, canvas.HoveredId);
        window.MouseMove(new Point(spot.X + 400, spot.Y + 300));

        Assert.Null(canvas.HoveredId);
    }

    /// <summary>Dragging a node moves it and pulls its neighbors along; releasing lets it settle again.</summary>
    [AvaloniaFact]
    public void Drag_MovesTheNodeAndTheGraphReacts()
    {
        var (host, window, canvas, graph) = Show();
        using var _ = host;
        Run(canvas, 400);
        const string id = "author:franz-kafka";
        var neighbour = graph.Graph.NeighborsOf(id)[0];
        var neighbourBefore = graph.Simulation.PositionOf(neighbour);
        var start = InWindow(canvas, window, id);

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(new Point(start.X + 30, start.Y + 10));
        window.MouseMove(new Point(start.X + 160, start.Y + 40));
        Run(canvas, 120);

        Assert.True(graph.Simulation.IsPinned(id));
        Assert.NotEqual(neighbourBefore, graph.Simulation.PositionOf(neighbour));
        Assert.False(graph.HasSelection);

        window.MouseUp(new Point(start.X + 160, start.Y + 40), MouseButton.Left);
        Run(canvas, 600);

        Assert.False(graph.Simulation.IsPinned(id));
        Assert.True(graph.Simulation.IsSettled);
        Assert.False(graph.HasSelection);
    }

    /// <summary>A plain click selects a node, and clicking empty space clears the selection.</summary>
    [AvaloniaFact]
    public void Click_SelectsAndDeselects()
    {
        var (host, window, canvas, graph) = Show();
        using var _ = host;
        Run(canvas, 400);
        const string node = "style:novella";
        var spot = InWindow(canvas, window, node);

        window.MouseDown(spot, MouseButton.Left);
        window.MouseUp(spot, MouseButton.Left);
        Assert.Equal(node, graph.SelectedId);

        var empty = canvas
            .TranslatePoint(new Point(canvas.Bounds.Width - 5, canvas.Bounds.Height - 5), window)!
            .Value;
        window.MouseDown(empty, MouseButton.Left);
        window.MouseUp(empty, MouseButton.Left);

        Assert.Null(graph.SelectedId);
    }

    /// <summary>Zoom buttons ease toward the new zoom, and the camera stops following the graph once the user zooms.</summary>
    [AvaloniaFact]
    public void Zoom_IsSmoothAndTakesOverTheCamera()
    {
        var (host, _, canvas, _) = Show();
        using var _ = host;
        Run(canvas, 400);
        var before = canvas.Zoom;
        Assert.True(canvas.IsAutoFitting);

        canvas.ZoomIn();
        canvas.Tick(1 / 60.0);
        var midway = canvas.Zoom;
        Run(canvas, 90);

        Assert.False(canvas.IsAutoFitting);
        Assert.InRange(midway, before, before * 1.35);
        Assert.Equal(before * 1.35, canvas.Zoom, 0.02);

        canvas.ZoomOut();
        Run(canvas, 90);
        Assert.Equal(before, canvas.Zoom, 0.02);
    }

    /// <summary>Centring on a node glides it to the middle of the canvas.</summary>
    [AvaloniaFact]
    public void CenterOn_GlidesTheNodeToTheMiddle()
    {
        var (host, _, canvas, _) = Show();
        using var _ = host;
        Run(canvas, 400);

        canvas.CenterOn("nationality:japan");
        Run(canvas, 180);

        var screen = canvas.ScreenPositionOf("nationality:japan");
        Assert.Equal(canvas.Bounds.Width / 2, screen.X, 1.0);
        Assert.Equal(canvas.Bounds.Height / 2, screen.Y, 1.0);
    }

    /// <summary>Refitting restores the overview after the user has zoomed away.</summary>
    [AvaloniaFact]
    public void FitToView_RestoresTheOverview()
    {
        var (host, _, canvas, _) = Show();
        using var _ = host;
        Run(canvas, 400);
        var fitted = canvas.Zoom;
        canvas.ZoomIn();
        canvas.ZoomIn();
        Run(canvas, 90);
        Assert.NotEqual(fitted, canvas.Zoom);

        canvas.FitToView();
        Run(canvas, 240);

        Assert.Equal(fitted, canvas.Zoom, 0.02);
        Assert.True(canvas.IsAutoFitting);
    }

    /// <summary>Selecting a node keeps the canvas animating (the halo pulses); clearing it lets it rest.</summary>
    [AvaloniaFact]
    public void Selection_PulsesUntilCleared()
    {
        var (host, _, canvas, graph) = Show();
        using var _ = host;
        Run(canvas, 400);
        Assert.False(canvas.IsMoving);

        graph.Select("author:albert-camus");
        Assert.True(canvas.IsMoving);
        graph.Select(null);
        Run(canvas, 120);

        Assert.False(canvas.IsMoving);
    }

    /// <summary>The viewport can place a view directly, and the fit it computes matches what Fit applies.</summary>
    [Fact]
    public void Viewport_ComputeFitMatchesFit()
    {
        LayoutPoint[] points = [new(0, 0), new(400, 200)];
        var viewport = new GraphViewport();
        viewport.Fit(points, new Size(800, 600));

        var (zoom, panX, panY) = GraphViewport.ComputeFit(points, new Size(800, 600));
        var other = new GraphViewport();
        other.SetView(zoom, panX, panY);

        Assert.Equal(viewport.Zoom, other.Zoom, 9);
        Assert.Equal(viewport.PanX, other.PanX, 9);
        Assert.Equal(viewport.PanY, other.PanY, 9);
        Assert.Equal(-1, other.HitTestIndex(new Point(-500, -500), 2, i => points[i], _ => 10));
        Assert.Equal(1, other.HitTestIndex(other.ToScreen(points[1]), 2, i => points[i], _ => 10));
    }
}
