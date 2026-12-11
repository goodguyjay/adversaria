using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Adversaria.App.Controls;

/// <summary>The window-control symbols a <see cref="CaptionGlyph"/> can draw.</summary>
public enum CaptionGlyphKind
{
    Minimize,
    Maximize,
    Restore,
    Close,
}

/// <summary>
/// A minimize / maximize / restore / close symbol drawn on the device pixel grid: a 10 pixel glyph
/// with 1 pixel lines at 100% scaling (scaled up in whole pixels on high-DPI screens), so horizontal
/// and vertical strokes are razor sharp instead of anti-aliased across two pixel rows.
/// </summary>
public sealed class CaptionGlyph : Control
{
    private const double GlyphSize = 10;

    public static readonly StyledProperty<CaptionGlyphKind> KindProperty =
        AvaloniaProperty.Register<CaptionGlyph, CaptionGlyphKind>(nameof(Kind));

    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<
        CaptionGlyph,
        IBrush?
    >(nameof(Stroke));

    /// <summary>Registers which property changes require a redraw.</summary>
    static CaptionGlyph()
    {
        AffectsRender<CaptionGlyph>(KindProperty, StrokeProperty);
    }

    /// <summary>Which symbol to draw.</summary>
    public CaptionGlyphKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <summary>The line color.</summary>
    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>The glyph is a fixed 10 device-independent pixels square.</summary>
    protected override Size MeasureOverride(Size availableSize) => new(GlyphSize, GlyphSize);

    /// <summary>Draws the glyph centered in the control, snapped to whole device pixels.</summary>
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var size = Math.Max(1, Math.Round(GlyphSize * scale));
        var thickness = Math.Max(1, Math.Round(scale));
        var gap = Math.Max(1, Math.Round(2 * scale));
        var left = Math.Round((Bounds.Width * scale - size) / 2);
        var top = Math.Round((Bounds.Height * scale - size) / 2);
        var half = thickness / 2;
        var pen = new Pen(Stroke, thickness, lineCap: PenLineCap.Flat);

        // Draw in device pixels so every coordinate below lands on the pixel grid.
        using var _ = context.PushTransform(Matrix.CreateScale(1 / scale, 1 / scale));
        switch (Kind)
        {
            case CaptionGlyphKind.Minimize:
                var y = top + Math.Floor(size / 2) + half;
                context.DrawLine(pen, new Point(left, y), new Point(left + size, y));
                break;
            case CaptionGlyphKind.Maximize:
                context.DrawRectangle(
                    null,
                    pen,
                    new Rect(left + half, top + half, size - thickness, size - thickness)
                );
                break;
            case CaptionGlyphKind.Restore:
                DrawRestore(context, pen, left, top, size, thickness, gap);
                break;
            default:
                context.DrawLine(pen, new Point(left, top), new Point(left + size, top + size));
                context.DrawLine(pen, new Point(left + size, top), new Point(left, top + size));
                break;
        }
    }

    /// <summary>Draws two overlapping squares: the front one complete, the back one only where it shows.</summary>
    private static void DrawRestore(
        DrawingContext context,
        Pen pen,
        double left,
        double top,
        double size,
        double thickness,
        double gap
    )
    {
        var half = thickness / 2;
        var side = size - gap;
        context.DrawRectangle(
            null,
            pen,
            new Rect(left + half, top + gap + half, side - thickness, side - thickness)
        );

        var right = left + size - half;
        var back = new StreamGeometry();
        using (var path = back.Open())
        {
            path.BeginFigure(new Point(left + gap + half, top + gap), false);
            path.LineTo(new Point(left + gap + half, top + half));
            path.LineTo(new Point(right, top + half));
            path.LineTo(new Point(right, top + side - half));
            path.LineTo(new Point(left + side, top + side - half));
            path.EndFigure(false);
        }
        context.DrawGeometry(null, pen, back);
    }
}
