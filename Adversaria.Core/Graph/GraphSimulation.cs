namespace Adversaria.Core.Graph;

/// <summary>
/// A live, steppable force simulation for the graph view: nodes repel, edges pull like springs, a
/// weak gravity keeps the whole thing together, and a cooling "alpha" lets it settle. Dragging a node
/// pins it and re-heats the simulation so the rest of the graph reacts, like a physical mobile.
/// Deterministic: the same graph, seed and sequence of calls always give the same positions.
/// </summary>
public sealed class GraphSimulation
{
    public const double IdealLength = 90;
    public const double AlphaMin = 0.004;

    private const double AlphaDecay = 0.022;
    private const double VelocityDecay = 0.62;
    private const double Gravity = 0.015;
    private const double MaxForce = 600;

    private readonly GraphModel _graph;
    private readonly Dictionary<string, int> _index = [];
    private readonly (int A, int B)[] _edges;
    private readonly double[] _x;
    private readonly double[] _y;
    private readonly double[] _vx;
    private readonly double[] _vy;
    private readonly bool[] _pinned;
    private readonly double _centerX;
    private readonly double _centerY;

    /// <summary>
    /// Starts a simulation from a known layout, pulled in toward the centre by
    /// <paramref name="startSpread"/> (0–1) so the graph visibly unfolds as it runs.
    /// </summary>
    public GraphSimulation(
        GraphModel graph,
        IReadOnlyDictionary<string, LayoutPoint> start,
        double width,
        double height,
        double startSpread = 0.2
    )
    {
        _graph = graph;
        _centerX = width / 2;
        _centerY = height / 2;
        var count = graph.Nodes.Count;
        _x = new double[count];
        _y = new double[count];
        _vx = new double[count];
        _vy = new double[count];
        _pinned = new bool[count];
        for (var i = 0; i < count; i++)
        {
            var node = graph.Nodes[i];
            _index[node.Id] = i;
            var point = start.TryGetValue(node.Id, out var p)
                ? p
                : new LayoutPoint(_centerX, _centerY);
            _x[i] = _centerX + (point.X - _centerX) * startSpread;
            _y[i] = _centerY + (point.Y - _centerY) * startSpread;
        }

        _edges = graph.Edges.Select(e => (_index[e.From], _index[e.To])).ToArray();
        Alpha = 1;
    }

    public GraphModel Graph => _graph;
    public int Count => _x.Length;

    /// <summary>The current heat; the simulation moves less as it falls toward <see cref="AlphaTarget"/>.</summary>
    public double Alpha { get; private set; }

    /// <summary>The heat the simulation settles at; raised while a node is being dragged.</summary>
    public double AlphaTarget { get; private set; }

    /// <summary>True once the graph has stopped moving and nothing is holding it warm.</summary>
    public bool IsSettled => Alpha < AlphaMin && AlphaTarget <= 0;

    /// <summary>Returns the index of a node id, or -1.</summary>
    public int IndexOf(string id) => _index.TryGetValue(id, out var i) ? i : -1;

    /// <summary>The current position of node <paramref name="index"/>.</summary>
    public LayoutPoint PositionAt(int index) => new(_x[index], _y[index]);

    /// <summary>The current position of a node by id (the centre for unknown ids).</summary>
    public LayoutPoint PositionOf(string id) =>
        IndexOf(id) is var i and >= 0 ? PositionAt(i) : new LayoutPoint(_centerX, _centerY);

    /// <summary>Whether a node is currently held in place by the user.</summary>
    public bool IsPinned(string id) => IndexOf(id) is var i and >= 0 && _pinned[i];

    /// <summary>Raises the heat so a settled graph moves again; <paramref name="alpha"/> is capped at 1.</summary>
    public void Reheat(double alpha = 0.5) => Alpha = Math.Max(Alpha, Math.Min(alpha, 1));

    /// <summary>Holds a node at a position (while it is dragged) and keeps the simulation warm.</summary>
    public void Pin(string id, double x, double y)
    {
        if (IndexOf(id) is not (var i and >= 0))
            return;

        _pinned[i] = true;
        _x[i] = x;
        _y[i] = y;
        _vx[i] = 0;
        _vy[i] = 0;
        AlphaTarget = 0.3;
        Reheat(0.3);
    }

    /// <summary>Releases a pinned node and lets the simulation cool down again.</summary>
    public void Unpin(string id)
    {
        if (IndexOf(id) is var i and >= 0)
            _pinned[i] = false;

        AlphaTarget = _pinned.Any(p => p) ? 0.3 : 0;
    }

    /// <summary>Advances the simulation by one tick.</summary>
    public void Step()
    {
        Alpha += (AlphaTarget - Alpha) * AlphaDecay;
        if (IsSettled)
            return;

        var count = _x.Length;
        var fx = new double[count];
        var fy = new double[count];

        for (var i = 0; i < count; i++)
        {
            for (var j = i + 1; j < count; j++)
            {
                var dx = _x[i] - _x[j];
                var dy = _y[i] - _y[j];
                var distance = Math.Max(Math.Sqrt(dx * dx + dy * dy), 1);
                var force = Math.Min(IdealLength * IdealLength / distance, MaxForce);
                var ux = dx / distance * force;
                var uy = dy / distance * force;
                fx[i] += ux;
                fy[i] += uy;
                fx[j] -= ux;
                fy[j] -= uy;
            }
        }

        foreach (var (a, b) in _edges)
        {
            var dx = _x[a] - _x[b];
            var dy = _y[a] - _y[b];
            var distance = Math.Max(Math.Sqrt(dx * dx + dy * dy), 1);
            var force = Math.Min(distance * distance / IdealLength, MaxForce);
            var ux = dx / distance * force;
            var uy = dy / distance * force;
            fx[a] -= ux;
            fy[a] -= uy;
            fx[b] += ux;
            fy[b] += uy;
        }

        for (var i = 0; i < count; i++)
        {
            if (_pinned[i])
                continue;

            fx[i] += (_centerX - _x[i]) * Gravity * IdealLength;
            fy[i] += (_centerY - _y[i]) * Gravity * IdealLength;
            _vx[i] = (_vx[i] + fx[i] * Alpha * 0.1) * VelocityDecay;
            _vy[i] = (_vy[i] + fy[i] * Alpha * 0.1) * VelocityDecay;
            _x[i] += _vx[i];
            _y[i] += _vy[i];
        }
    }

    /// <summary>Runs ticks until the simulation settles or <paramref name="maxSteps"/> is reached.</summary>
    public int RunToRest(int maxSteps = 2000)
    {
        var steps = 0;
        while (!IsSettled && steps < maxSteps)
        {
            Step();
            steps++;
        }

        return steps;
    }

    /// <summary>The bounding box of all node positions, or null for an empty graph.</summary>
    public (double MinX, double MinY, double MaxX, double MaxY)? Bounds() =>
        _x.Length == 0 ? null : (_x.Min(), _y.Min(), _x.Max(), _y.Max());
}
