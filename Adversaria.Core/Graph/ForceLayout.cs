namespace Adversaria.Core.Graph;

/// <summary>A point in the layout plane.</summary>
public readonly record struct LayoutPoint(double X, double Y);

/// <summary>
/// A hand-rolled Fruchterman–Reingold spring embedder: every pair of nodes repels, every edge
/// attracts, and a cooling temperature limits how far nodes move per iteration. The simulation runs
/// in unbounded space with a fixed ideal edge length (so nodes never pile up against the frame),
/// a weak pull toward the centre keeps disconnected components together, and the result is finally
/// scaled uniformly into the requested frame. Deterministic for a given seed.
/// </summary>
public static class ForceLayout
{
    private const double IdealLength = 70;
    private const double Gravity = 0.04;

    /// <summary>
    /// Computes a position for every node inside a <paramref name="width"/> by <paramref name="height"/>
    /// frame (keeping <paramref name="margin"/> free). The same graph and seed always give the same layout.
    /// </summary>
    public static IReadOnlyDictionary<string, LayoutPoint> Compute(
        GraphModel graph,
        double width,
        double height,
        int seed = 1,
        int iterations = 400,
        double margin = 40
    )
    {
        var count = graph.Nodes.Count;
        var result = new Dictionary<string, LayoutPoint>(count);
        if (count == 0)
            return result;

        if (count == 1)
        {
            result[graph.Nodes[0].Id] = new LayoutPoint(width / 2, height / 2);
            return result;
        }

        var index = new Dictionary<string, int>(count);
        for (var i = 0; i < count; i++)
            index[graph.Nodes[i].Id] = i;

        var x = new double[count];
        var y = new double[count];
        var random = new Random(seed);
        var radius = IdealLength * Math.Sqrt(count) / 2;
        for (var i = 0; i < count; i++)
        {
            // Start on a ring with jitter so no two nodes share a position.
            var angle = 2 * Math.PI * i / count;
            x[i] = radius * Math.Cos(angle) + (random.NextDouble() - 0.5) * 10;
            y[i] = radius * Math.Sin(angle) + (random.NextDouble() - 0.5) * 10;
        }

        var edges = graph.Edges.Select(e => (A: index[e.From], B: index[e.To])).ToList();
        var temperature = IdealLength * Math.Sqrt(count) / 4;
        var cooling = temperature / (iterations + 1);
        var dx = new double[count];
        var dy = new double[count];
        var k = IdealLength;

        for (var step = 0; step < iterations; step++)
        {
            Array.Clear(dx);
            Array.Clear(dy);

            for (var i = 0; i < count; i++)
            {
                for (var j = i + 1; j < count; j++)
                {
                    var vx = x[i] - x[j];
                    var vy = y[i] - y[j];
                    var distance = Math.Max(Math.Sqrt(vx * vx + vy * vy), 0.01);
                    var force = k * k / distance;
                    var fx = vx / distance * force;
                    var fy = vy / distance * force;
                    dx[i] += fx;
                    dy[i] += fy;
                    dx[j] -= fx;
                    dy[j] -= fy;
                }
            }

            foreach (var (a, b) in edges)
            {
                var vx = x[a] - x[b];
                var vy = y[a] - y[b];
                var distance = Math.Max(Math.Sqrt(vx * vx + vy * vy), 0.01);
                var force = distance * distance / k;
                var fx = vx / distance * force;
                var fy = vy / distance * force;
                dx[a] -= fx;
                dy[a] -= fy;
                dx[b] += fx;
                dy[b] += fy;
            }

            for (var i = 0; i < count; i++)
            {
                // Gravity toward the origin, so separate components stay close together.
                dx[i] -= x[i] * Gravity * k / 10;
                dy[i] -= y[i] * Gravity * k / 10;

                var length = Math.Max(Math.Sqrt(dx[i] * dx[i] + dy[i] * dy[i]), 0.01);
                var limited = Math.Min(length, temperature);
                x[i] += dx[i] / length * limited;
                y[i] += dy[i] / length * limited;
            }

            temperature -= cooling;
        }

        return FitToFrame(graph, x, y, width, height, margin);
    }

    /// <summary>Scales the raw simulation coordinates uniformly into the frame and centres them.</summary>
    private static Dictionary<string, LayoutPoint> FitToFrame(
        GraphModel graph,
        double[] x,
        double[] y,
        double width,
        double height,
        double margin
    )
    {
        var minX = x.Min();
        var maxX = x.Max();
        var minY = y.Min();
        var maxY = y.Max();
        var spanX = Math.Max(maxX - minX, 1);
        var spanY = Math.Max(maxY - minY, 1);
        // Never stretch a small graph beyond twice the simulated spacing.
        var scale = Math.Min(
            Math.Min((width - 2 * margin) / spanX, (height - 2 * margin) / spanY),
            2
        );
        var result = new Dictionary<string, LayoutPoint>(x.Length);
        for (var i = 0; i < x.Length; i++)
        {
            result[graph.Nodes[i].Id] = new LayoutPoint(
                width / 2 + (x[i] - (minX + maxX) / 2) * scale,
                height / 2 + (y[i] - (minY + maxY) / 2) * scale
            );
        }

        return result;
    }
}
