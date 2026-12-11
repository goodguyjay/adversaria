using Adversaria.Core.Graph;
using Avalonia;

namespace Adversaria.App.Controls;

/// <summary>
/// The pan/zoom transform between graph (world) coordinates and control (screen) coordinates,
/// kept free of any control so its maths can be tested directly.
/// </summary>
public sealed class GraphViewport
{
    public const double MinZoom = 0.25;
    public const double MaxZoom = 5;

    public double Zoom { get; private set; } = 1;
    public double PanX { get; private set; }
    public double PanY { get; private set; }

    /// <summary>Converts a graph position to a control position.</summary>
    public Point ToScreen(LayoutPoint world) => new(world.X * Zoom + PanX, world.Y * Zoom + PanY);

    /// <summary>Converts a control position to a graph position.</summary>
    public LayoutPoint ToWorld(Point screen) =>
        new((screen.X - PanX) / Zoom, (screen.Y - PanY) / Zoom);

    /// <summary>Moves the view by a screen-space delta (dragging the background).</summary>
    public void PanBy(double dx, double dy)
    {
        PanX += dx;
        PanY += dy;
    }

    /// <summary>Multiplies the zoom by <paramref name="factor"/> while keeping the point under the cursor fixed.</summary>
    public void ZoomAt(Point screen, double factor)
    {
        var world = ToWorld(screen);
        Zoom = Math.Clamp(Zoom * factor, MinZoom, MaxZoom);
        PanX = screen.X - world.X * Zoom;
        PanY = screen.Y - world.Y * Zoom;
    }

    /// <summary>Scales and centres the view so every position fits inside the control with a margin.</summary>
    public void Fit(IEnumerable<LayoutPoint> points, Size size, double margin = 60)
    {
        var list = points.ToList();
        if (list.Count == 0 || size.Width <= 0 || size.Height <= 0)
        {
            Zoom = 1;
            PanX = 0;
            PanY = 0;
            return;
        }

        var minX = list.Min(p => p.X);
        var maxX = list.Max(p => p.X);
        var minY = list.Min(p => p.Y);
        var maxY = list.Max(p => p.Y);
        var width = Math.Max(maxX - minX, 1);
        var height = Math.Max(maxY - minY, 1);
        Zoom = Math.Clamp(
            Math.Min((size.Width - 2 * margin) / width, (size.Height - 2 * margin) / height),
            MinZoom,
            1.6
        );
        PanX = size.Width / 2 - (minX + width / 2) * Zoom;
        PanY = size.Height / 2 - (minY + height / 2) * Zoom;
    }

    /// <summary>
    /// Computes the zoom and pan that would fit every point inside the control with a margin,
    /// without applying them (so the canvas can glide toward the result).
    /// </summary>
    public static (double Zoom, double PanX, double PanY) ComputeFit(
        IReadOnlyList<LayoutPoint> points,
        Size size,
        double margin = 60
    )
    {
        if (points.Count == 0 || size.Width <= 0 || size.Height <= 0)
            return (1, 0, 0);

        var minX = points.Min(p => p.X);
        var maxX = points.Max(p => p.X);
        var minY = points.Min(p => p.Y);
        var maxY = points.Max(p => p.Y);
        var width = Math.Max(maxX - minX, 1);
        var height = Math.Max(maxY - minY, 1);
        var zoom = Math.Clamp(
            Math.Min((size.Width - 2 * margin) / width, (size.Height - 2 * margin) / height),
            MinZoom,
            1.6
        );
        return (
            zoom,
            size.Width / 2 - (minX + width / 2) * zoom,
            size.Height / 2 - (minY + height / 2) * zoom
        );
    }

    /// <summary>Sets the zoom (clamped) and pan directly.</summary>
    public void SetView(double zoom, double panX, double panY)
    {
        Zoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        PanX = panX;
        PanY = panY;
    }

    /// <summary>
    /// Returns the index of the node nearest to the point whose on-screen circle contains it, or -1.
    /// Positions and radii are supplied per index so the caller can read live simulation state.
    /// </summary>
    public int HitTestIndex(
        Point screen,
        int count,
        Func<int, LayoutPoint> positionOf,
        Func<int, double> radiusOf,
        double slack = 4
    )
    {
        var best = -1;
        var bestDistance = double.MaxValue;
        for (var i = 0; i < count; i++)
        {
            var position = ToScreen(positionOf(i));
            var distance = Math.Sqrt(
                Math.Pow(position.X - screen.X, 2) + Math.Pow(position.Y - screen.Y, 2)
            );
            if (!(distance <= radiusOf(i) + slack) || !(distance < bestDistance))
                continue;
            best = i;
            bestDistance = distance;
        }

        return best;
    }

    /// <summary>Moves the view so a graph position sits in the middle of the control.</summary>
    public void CenterOn(LayoutPoint world, Size size)
    {
        PanX = size.Width / 2 - world.X * Zoom;
        PanY = size.Height / 2 - world.Y * Zoom;
    }

    /// <summary>
    /// Returns the id of the topmost node whose circle (of the given screen radius) contains the
    /// point, or null. <paramref name="radiusOf"/> supplies each node's on-screen radius.
    /// </summary>
    public string? HitTest(
        Point screen,
        IReadOnlyList<GraphNode> nodes,
        IReadOnlyDictionary<string, LayoutPoint> layout,
        Func<GraphNode, double> radiusOf,
        double slack = 4
    )
    {
        string? best = null;
        var bestDistance = double.MaxValue;
        foreach (var node in nodes)
        {
            if (!layout.TryGetValue(node.Id, out var world))
                continue;

            var position = ToScreen(world);
            var distance = Math.Sqrt(
                Math.Pow(position.X - screen.X, 2) + Math.Pow(position.Y - screen.Y, 2)
            );
            if (!(distance <= radiusOf(node) + slack) || !(distance < bestDistance))
                continue;
            best = node.Id;
            bestDistance = distance;
        }

        return best;
    }
}
