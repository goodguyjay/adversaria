using System.Globalization;
using Adversaria.Core.Graph;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Adversaria.App.Controls;

/// <summary>
/// The live connections graph. A force simulation runs continuously: nodes spring into place when
/// the page opens, can be dragged around (their neighbours follow), glow and grow under the pointer,
/// and the camera glides for zooming, centring and fitting. Authors are filled circles,
/// nationalities solid rings, styles dashed rings.
/// </summary>
public sealed class GraphCanvas : Control
{
    public static readonly StyledProperty<GraphSimulation?> SimulationProperty =
        AvaloniaProperty.Register<GraphCanvas, GraphSimulation?>(nameof(Simulation));

    public static readonly StyledProperty<string?> SelectedIdProperty = AvaloniaProperty.Register<
        GraphCanvas,
        string?
    >(nameof(SelectedId));

    public static readonly StyledProperty<IReadOnlySet<string>?> MatchIdsProperty =
        AvaloniaProperty.Register<GraphCanvas, IReadOnlySet<string>?>(nameof(MatchIds));

    public static readonly StyledProperty<IBrush?> AuthorBrushProperty = AvaloniaProperty.Register<
        GraphCanvas,
        IBrush?
    >(nameof(AuthorBrush));

    public static readonly StyledProperty<IBrush?> NationalityBrushProperty =
        AvaloniaProperty.Register<GraphCanvas, IBrush?>(nameof(NationalityBrush));

    public static readonly StyledProperty<IBrush?> StyleBrushProperty = AvaloniaProperty.Register<
        GraphCanvas,
        IBrush?
    >(nameof(StyleBrush));

    public static readonly StyledProperty<IBrush?> EdgeBrushProperty = AvaloniaProperty.Register<
        GraphCanvas,
        IBrush?
    >(nameof(EdgeBrush));

    public static readonly StyledProperty<IBrush?> NodeFillBrushProperty =
        AvaloniaProperty.Register<GraphCanvas, IBrush?>(nameof(NodeFillBrush));

    public static readonly StyledProperty<IBrush?> LabelBrushProperty = AvaloniaProperty.Register<
        GraphCanvas,
        IBrush?
    >(nameof(LabelBrush));

    public static readonly StyledProperty<IBrush?> OutlineBrushProperty = AvaloniaProperty.Register<
        GraphCanvas,
        IBrush?
    >(nameof(OutlineBrush));

    private const double DragThreshold = 4;

    private readonly GraphViewport _viewport = new();
    private double[] _emphasis = [];
    private double[] _scale = [];
    private double _time;
    private TimeSpan _lastFrame;
    private bool _frameRequested;
    private bool _fitConverged;
    private double? _zoomTarget;
    private Point _zoomAnchor;
    private string? _centerId;
    private string? _focusId;
    private HashSet<string> _focusNeighbors = [];
    private string? _pressedId;
    private bool _dragging;
    private bool _panning;
    private bool _moved;
    private Point _pressPoint;
    private Point _lastPointer;

    /// <summary>Creates the canvas; resizing the control makes an active auto-fit follow the new size.</summary>
    public GraphCanvas()
    {
        SizeChanged += (_, _) =>
        {
            _fitConverged = false;
            RequestFrame();
        };
    }

    /// <summary>Registers which property changes affect layout or rendering.</summary>
    static GraphCanvas()
    {
        AffectsRender<GraphCanvas>(
            SimulationProperty,
            SelectedIdProperty,
            MatchIdsProperty,
            AuthorBrushProperty,
            NationalityBrushProperty,
            StyleBrushProperty,
            EdgeBrushProperty,
            NodeFillBrushProperty,
            LabelBrushProperty,
            OutlineBrushProperty
        );
        SimulationProperty.Changed.AddClassHandler<GraphCanvas>((c, _) => c.OnSimulationChanged());
        SelectedIdProperty.Changed.AddClassHandler<GraphCanvas>((c, _) => c.RequestFrame());
        MatchIdsProperty.Changed.AddClassHandler<GraphCanvas>((c, _) => c.RequestFrame());
    }

    public GraphSimulation? Simulation
    {
        get => GetValue(SimulationProperty);
        set => SetValue(SimulationProperty, value);
    }

    public string? SelectedId
    {
        get => GetValue(SelectedIdProperty);
        set => SetValue(SelectedIdProperty, value);
    }

    public IReadOnlySet<string>? MatchIds
    {
        get => GetValue(MatchIdsProperty);
        set => SetValue(MatchIdsProperty, value);
    }

    public IBrush? AuthorBrush
    {
        get => GetValue(AuthorBrushProperty);
        set => SetValue(AuthorBrushProperty, value);
    }

    public IBrush? NationalityBrush
    {
        get => GetValue(NationalityBrushProperty);
        set => SetValue(NationalityBrushProperty, value);
    }

    public IBrush? StyleBrush
    {
        get => GetValue(StyleBrushProperty);
        set => SetValue(StyleBrushProperty, value);
    }

    public IBrush? EdgeBrush
    {
        get => GetValue(EdgeBrushProperty);
        set => SetValue(EdgeBrushProperty, value);
    }

    public IBrush? NodeFillBrush
    {
        get => GetValue(NodeFillBrushProperty);
        set => SetValue(NodeFillBrushProperty, value);
    }

    public IBrush? LabelBrush
    {
        get => GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    public IBrush? OutlineBrush
    {
        get => GetValue(OutlineBrushProperty);
        set => SetValue(OutlineBrushProperty, value);
    }

    /// <summary>The current zoom factor.</summary>
    public double Zoom => _viewport.Zoom;

    /// <summary>The id of the node under the pointer, if any.</summary>
    public string? HoveredId { get; private set; }

    /// <summary>Whether the camera is still following the graph as it unfolds (until the user takes over).</summary>
    public bool IsAutoFitting { get; private set; } = true;

    /// <summary>Whether anything on screen is still moving, fading or being dragged.</summary>
    public bool IsMoving =>
        Simulation is { IsSettled: false }
        || _dragging
        || _zoomTarget is not null
        || _centerId is not null
        || (IsAutoFitting && !_fitConverged && Simulation is { Count: > 0 })
        || SelectedId is not null
        || HasPendingFades();

    /// <summary>Raised when the user clicks a node (its id) or empty space (null).</summary>
    public event EventHandler<string?>? NodeClicked;

    /// <summary>Zooms in around the center of the control.</summary>
    public void ZoomIn() => ZoomBy(1.35, new Point(Bounds.Width / 2, Bounds.Height / 2));

    /// <summary>Zooms out around the center of the control.</summary>
    public void ZoomOut() => ZoomBy(1 / 1.35, new Point(Bounds.Width / 2, Bounds.Height / 2));

    /// <summary>Makes the camera glide to show the whole graph, and keep following it while it moves.</summary>
    public void FitToView()
    {
        IsAutoFitting = true;
        _fitConverged = false;
        _zoomTarget = null;
        _centerId = null;
        RequestFrame();
    }

    /// <summary>Makes the camera glide so a node sits in the middle of the control (following it if it moves).</summary>
    public void CenterOn(string nodeId)
    {
        IsAutoFitting = false;
        _centerId = nodeId;
        RequestFrame();
    }

    /// <summary>Where a node currently is inside the control (for tests and tooltips).</summary>
    public Point ScreenPositionOf(string nodeId) =>
        Simulation is { } simulation ? _viewport.ToScreen(simulation.PositionOf(nodeId)) : default;

    /// <summary>
    /// Advances physics, camera and fades by <paramref name="seconds"/>. Called once per display
    /// frame; exposed so tests can step the animation deterministically.
    /// </summary>
    public void Tick(double seconds)
    {
        seconds = Math.Clamp(seconds, 0.001, 0.05);
        _time += seconds;
        if (Simulation is { } simulation)
        {
            EnsureArrays(simulation);
            var steps = simulation.Alpha > 0.15 ? 2 : 1;
            for (var i = 0; i < steps; i++)
                simulation.Step();

            UpdateFocus(simulation);
            AnimateFades(simulation, seconds);
            AnimateCamera(simulation, seconds);
        }

        InvalidateVisual();
    }

    /// <summary>Draws edges, then nodes, with hovered and selected nodes on top and glowing.</summary>
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        // A transparent fill makes the whole area hit-testable for dragging and clicks.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Simulation is not { Count: > 0 } simulation)
            return;

        EnsureArrays(simulation);
        var nodes = simulation.Graph.Nodes;
        foreach (var edge in simulation.Graph.Edges)
        {
            var a = simulation.IndexOf(edge.From);
            var b = simulation.IndexOf(edge.To);
            var linked = _focusId is not null && (edge.From == _focusId || edge.To == _focusId);
            var opacity = Math.Min(_emphasis[a], _emphasis[b]);
            using (context.PushOpacity(linked ? 1 : 0.15 + 0.7 * opacity))
            {
                var pen = new Pen(linked ? AuthorBrush : EdgeBrush, linked ? 2.2 : 1.2);
                context.DrawLine(
                    pen,
                    _viewport.ToScreen(simulation.PositionAt(a)),
                    _viewport.ToScreen(simulation.PositionAt(b))
                );
            }
        }

        var focusIndex = _focusId is null ? -1 : simulation.IndexOf(_focusId);
        for (var i = 0; i < nodes.Count; i++)
        {
            if (i != focusIndex)
                DrawNode(context, simulation, i);
        }

        if (focusIndex >= 0)
            DrawNode(context, simulation, focusIndex);
    }

    /// <summary>Draws one node: glow, body, and label.</summary>
    private void DrawNode(DrawingContext context, GraphSimulation simulation, int index)
    {
        var node = simulation.Graph.Nodes[index];
        var center = _viewport.ToScreen(simulation.PositionAt(index));
        var radius = RadiusOf(index);
        var emphasised = _emphasis[index];
        var isSelected = node.Id == SelectedId;
        var isHovered = node.Id == HoveredId;

        using (context.PushOpacity(0.22 + 0.78 * emphasised))
        {
            if (isSelected || isHovered)
                DrawGlow(context, center, radius, isSelected);

            switch (node.Kind)
            {
                case GraphNodeKind.Author:
                    context.DrawEllipse(
                        AuthorBrush,
                        new Pen(OutlineBrush, 2),
                        center,
                        radius,
                        radius
                    );
                    break;
                case GraphNodeKind.Nationality:
                    context.DrawEllipse(
                        NodeFillBrush,
                        new Pen(NationalityBrush, 2.5),
                        center,
                        radius,
                        radius
                    );
                    break;
                case GraphNodeKind.Style:
                default:
                    var dashed = new Pen(StyleBrush, 2.5, new DashStyle([1.2, 1.2], 0));
                    context.DrawEllipse(NodeFillBrush, dashed, center, radius, radius);
                    break;
            }

            if (isSelected)
            {
                var pulse = 0.5 + 0.5 * Math.Sin(_time * 3.2);
                context.DrawEllipse(
                    null,
                    new Pen(AuthorBrush, 2),
                    center,
                    radius + 5 + 3 * pulse,
                    radius + 5 + 3 * pulse
                );
            }

            DrawLabel(context, node, center, radius, isSelected || isHovered || emphasised > 0.95);
        }
    }

    /// <summary>Draws a soft radial halo behind a hovered or selected node.</summary>
    private void DrawGlow(DrawingContext context, Point center, double radius, bool selected)
    {
        if ((AuthorBrush as ISolidColorBrush)?.Color is not { } color)
            return;

        var glow = new RadialGradientBrush
        {
            GradientStops =
            [
                new GradientStop(
                    Color.FromArgb((byte)(selected ? 110 : 80), color.R, color.G, color.B),
                    0
                ),
                new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1),
            ],
        };
        var reach = radius * 3.2;
        context.DrawEllipse(glow, null, center, reach, reach);
    }

    /// <summary>Draws a node's name beside it; at low zoom only authors and emphasized nodes get one.</summary>
    private void DrawLabel(
        DrawingContext context,
        GraphNode node,
        Point center,
        double radius,
        bool emphasised
    )
    {
        var author = node.Kind == GraphNodeKind.Author;
        if (!emphasised && !author && _viewport.Zoom < 0.6)
            return;

        var text = new FormattedText(
            node.Label,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(
                LabelFont(),
                FontStyle.Normal,
                author || emphasised ? FontWeight.SemiBold : FontWeight.Normal
            ),
            author ? 14 : 13,
            LabelBrush
        );
        var origin = author
            ? new Point(center.X - text.Width / 2, center.Y - radius - text.Height - 4)
            : new Point(center.X + radius + 6, center.Y - text.Height / 2);
        context.DrawText(text, origin);
    }

    /// <summary>The theme's UI font, falling back to the default font family.</summary>
    private FontFamily LabelFont() =>
        this.TryFindResource("UiFont", ActualThemeVariant, out var font)
        && font is FontFamily family
            ? family
            : FontFamily.Default;

    /// <summary>The on-screen radius of a node: authors grow with their book count; hover grows it further.</summary>
    private double RadiusOf(int index)
    {
        var node = Simulation!.Graph.Nodes[index];
        var baseRadius = node.Kind switch
        {
            GraphNodeKind.Author => 12 + Math.Min(node.BookCount, 6),
            GraphNodeKind.Nationality => 11 + Math.Min(node.BookCount / 3.0, 3),
            _ => 12 + Math.Min(node.BookCount / 3.0, 3),
        };
        return baseRadius * Math.Pow(_viewport.Zoom, 0.55) * _scale[index];
    }

    /// <summary>Resets animation state when a new simulation is assigned and starts the frame loop.</summary>
    private void OnSimulationChanged()
    {
        _fitConverged = false;
        _emphasis = [];
        _scale = [];
        IsAutoFitting = true;
        _zoomTarget = null;
        _centerId = null;
        HoveredId = null;
        _focusId = null;
        _focusNeighbors = [];
        if (Simulation is { } simulation)
        {
            EnsureArrays(simulation);
            // Start already fitted so the unfolding graph never begins off-screen.
            var (zoom, panX, panY) = GraphViewport.ComputeFit(Points(simulation), Bounds.Size);
            _viewport.SetView(zoom, panX, panY);
        }

        RequestFrame();
    }

    /// <summary>Sizes the per-node animation arrays to the current simulation.</summary>
    private void EnsureArrays(GraphSimulation simulation)
    {
        if (_emphasis.Length == simulation.Count)
            return;

        _emphasis = [.. Enumerable.Repeat(1.0, simulation.Count)];
        _scale = [.. Enumerable.Repeat(1.0, simulation.Count)];
    }

    /// <summary>Returns every node position as layout points.</summary>
    private static List<LayoutPoint> Points(GraphSimulation simulation) =>
        Enumerable.Range(0, simulation.Count).Select(simulation.PositionAt).ToList();

    /// <summary>Works out which node is in focus (hover wins over selection) and its neighbours.</summary>
    private void UpdateFocus(GraphSimulation simulation)
    {
        var focus = HoveredId ?? SelectedId;
        if (focus == _focusId)
            return;

        _focusId = focus;
        _focusNeighbors = focus is null ? [] : [.. simulation.Graph.NeighborsOf(focus), focus];
    }

    /// <summary>Eases each node's emphasis (dimming) and size toward where the focus and search put it.</summary>
    private void AnimateFades(GraphSimulation simulation, double seconds)
    {
        var ease = 1 - Math.Exp(-seconds * 14);
        var nodes = simulation.Graph.Nodes;
        for (var i = 0; i < nodes.Count; i++)
        {
            var id = nodes[i].Id;
            double target;
            if (MatchIds is { } matches)
                target = matches.Contains(id) ? 1 : 0.25;
            else if (_focusId is null)
                target = 1;
            else
                target = _focusNeighbors.Contains(id) ? 1 : 0.2;

            var scale =
                id == HoveredId ? 1.3
                : id == SelectedId ? 1.15
                : 1;
            _emphasis[i] += (target - _emphasis[i]) * ease;
            _scale[i] += (scale - _scale[i]) * ease;
        }
    }

    /// <summary>True while any node is still easing toward its target emphasis or size.</summary>
    private bool HasPendingFades()
    {
        if (Simulation is not { } simulation || _emphasis.Length != simulation.Count)
            return false;

        var nodes = simulation.Graph.Nodes;
        for (var i = 0; i < nodes.Count; i++)
        {
            var id = nodes[i].Id;
            var emphasisTarget =
                MatchIds is { } matches ? (matches.Contains(id) ? 1 : 0.25)
                : _focusId is null ? 1
                : _focusNeighbors.Contains(id) ? 1
                : 0.2;
            var scaleTarget =
                id == HoveredId ? 1.3
                : id == SelectedId ? 1.15
                : 1;
            if (
                Math.Abs(_emphasis[i] - emphasisTarget) > 0.01
                || Math.Abs(_scale[i] - scaleTarget) > 0.01
            )
                return true;
        }

        return false;
    }

    /// <summary>Glides the camera: auto-fit while the graph unfolds, smooth zoom, and centring on a node.</summary>
    private void AnimateCamera(GraphSimulation simulation, double seconds)
    {
        var ease = 1 - Math.Exp(-seconds * 6);
        if (IsAutoFitting && Bounds.Width > 0)
        {
            var (zoom, panX, panY) = GraphViewport.ComputeFit(Points(simulation), Bounds.Size);
            _viewport.SetView(
                _viewport.Zoom + (zoom - _viewport.Zoom) * ease,
                _viewport.PanX + (panX - _viewport.PanX) * ease,
                _viewport.PanY + (panY - _viewport.PanY) * ease
            );
            _fitConverged =
                simulation.IsSettled
                && Math.Abs(zoom - _viewport.Zoom) < 0.002
                && Math.Abs(panX - _viewport.PanX) < 0.5
                && Math.Abs(panY - _viewport.PanY) < 0.5;
        }

        if (_zoomTarget is { } target)
        {
            var factor = Math.Pow(target / _viewport.Zoom, 1 - Math.Exp(-seconds * 14));
            _viewport.ZoomAt(_zoomAnchor, factor);
            if (Math.Abs(Math.Log(target / _viewport.Zoom)) < 0.003)
                _zoomTarget = null;
        }

        if (_centerId is { } id && Bounds.Width > 0)
        {
            var world = simulation.PositionOf(id);
            var wantedX = Bounds.Width / 2 - world.X * _viewport.Zoom;
            var wantedY = Bounds.Height / 2 - world.Y * _viewport.Zoom;
            _viewport.SetView(
                _viewport.Zoom,
                _viewport.PanX + (wantedX - _viewport.PanX) * ease,
                _viewport.PanY + (wantedY - _viewport.PanY) * ease
            );
            if (
                Math.Abs(wantedX - _viewport.PanX) < 0.5
                && Math.Abs(wantedY - _viewport.PanY) < 0.5
                && simulation.IsSettled
            )
            {
                _centerId = null;
            }
        }
    }

    /// <summary>Starts a smooth zoom toward the current zoom times a factor, anchored at a point.</summary>
    private void ZoomBy(double factor, Point anchor)
    {
        IsAutoFitting = false;
        _centerId = null;
        var current = _zoomTarget ?? _viewport.Zoom;
        _zoomTarget = Math.Clamp(current * factor, GraphViewport.MinZoom, GraphViewport.MaxZoom);
        _zoomAnchor = anchor;
        RequestFrame();
    }

    /// <summary>Asks the display for the next animation frame, unless one is already pending.</summary>
    private void RequestFrame()
    {
        if (_frameRequested || TopLevel.GetTopLevel(this) is not { } top || !IsMoving)
        {
            InvalidateVisual();
            return;
        }

        _frameRequested = true;
        top.RequestAnimationFrame(OnFrame);
    }

    /// <summary>The display-frame callback: steps the animation and requests another frame while needed.</summary>
    private void OnFrame(TimeSpan now)
    {
        _frameRequested = false;
        var seconds = _lastFrame == TimeSpan.Zero ? 0.016 : (now - _lastFrame).TotalSeconds;
        _lastFrame = now;
        Tick(seconds);
        if (IsMoving)
            RequestFrame();
        else
            _lastFrame = TimeSpan.Zero;
    }

    /// <summary>Starts the animation loop when the control joins the visual tree.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _lastFrame = TimeSpan.Zero;
        RequestFrame();
    }

    /// <summary>Zooms smoothly around the pointer with the mouse wheel.</summary>
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        ZoomBy(Math.Pow(1.18, e.Delta.Y), e.GetPosition(this));
        e.Handled = true;
    }

    /// <summary>Starts dragging a node, or panning when the press landed on empty space.</summary>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        _pressPoint = _lastPointer = e.GetPosition(this);
        _moved = false;
        _pressedId = HitNode(_pressPoint);
        _panning = _pressedId is null;
        e.Pointer.Capture(this);
    }

    /// <summary>Drags a node (the rest of the graph reacts), pans, or updates the hover highlight.</summary>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var position = e.GetPosition(this);
        if (_pressedId is not null && Simulation is { } simulation)
        {
            if (!_dragging && Distance(position, _pressPoint) > DragThreshold)
            {
                _dragging = true;
                IsAutoFitting = false;
                _centerId = null;
            }

            if (!_dragging)
                return;

            var world = _viewport.ToWorld(position);
            simulation.Pin(_pressedId, world.X, world.Y);
            RequestFrame();

            return;
        }

        if (_panning)
        {
            var delta = position - _lastPointer;
            _moved |= Distance(position, _pressPoint) > DragThreshold;
            if (_moved)
            {
                IsAutoFitting = false;
                _centerId = null;
                _viewport.PanBy(delta.X, delta.Y);
                InvalidateVisual();
            }

            _lastPointer = position;
            return;
        }

        SetHover(HitNode(position));
    }

    /// <summary>Ends a drag (releasing the node) or counts a still press as a click on a node or on empty space.</summary>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_pressedId is null && !_panning)
            return;

        e.Pointer.Capture(null);
        var pressed = _pressedId;
        var wasDragging = _dragging;
        var wasMoved = _moved;
        _pressedId = null;
        _dragging = false;
        _panning = false;
        if (pressed is not null && wasDragging)
        {
            Simulation?.Unpin(pressed);
            RequestFrame();
        }
        else if (!wasMoved)
        {
            NodeClicked?.Invoke(this, pressed);
        }

        SetHover(HitNode(e.GetPosition(this)));
    }

    /// <summary>Clears the hover highlight when the pointer leaves the canvas.</summary>
    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_pressedId is null)
            SetHover(null);
    }

    /// <summary>Double-clicking empty space refits the whole graph.</summary>
    protected override void OnDoubleTapped(TappedEventArgs e)
    {
        base.OnDoubleTapped(e);
        if (HitNode(e.GetPosition(this)) is null)
            FitToView();
    }

    /// <summary>Records which node the pointer is over and updates the cursor.</summary>
    private void SetHover(string? id)
    {
        if (id == HoveredId)
            return;

        HoveredId = id;
        Cursor = id is null ? null : new Cursor(StandardCursorType.Hand);
        RequestFrame();
    }

    /// <summary>Returns the node under a control position, if any.</summary>
    private string? HitNode(Point position)
    {
        if (Simulation is not { Count: > 0 } simulation)
            return null;

        EnsureArrays(simulation);
        var index = _viewport.HitTestIndex(
            position,
            simulation.Count,
            simulation.PositionAt,
            RadiusOf
        );
        return index < 0 ? null : simulation.Graph.Nodes[index].Id;
    }

    /// <summary>Straight-line distance between two points.</summary>
    private static double Distance(Point a, Point b) =>
        Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
