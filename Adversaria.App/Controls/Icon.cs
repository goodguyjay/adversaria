using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Adversaria.App.Controls;

/// <summary>
/// A stroke icon drawn from a path on a 24x24 grid (the Feather convention). The grid is scaled to
/// fit the control and centered in it, so an icon always sits exactly in the middle of its button no
/// matter how wide or tall its drawing is, and its line width stays constant when the size changes.
/// </summary>
public sealed class Icon : Control
{
    private const double Grid = 24;

    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<
        Icon,
        Geometry?
    >(nameof(Data));

    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<
        Icon,
        IBrush?
    >(nameof(Stroke));

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<Icon, double>(nameof(StrokeThickness), 1.8);

    /// <summary>Registers which property changes require a redraw.</summary>
    static Icon()
    {
        AffectsRender<Icon>(DataProperty, StrokeProperty, StrokeThicknessProperty);
    }

    /// <summary>The icon's outline, drawn on a 24x24 grid.</summary>
    public Geometry? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    /// <summary>The line color.</summary>
    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>The line width in device-independent pixels, whatever the icon's size.</summary>
    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>Natural size when no Width or Height is set.</summary>
    protected override Size MeasureOverride(Size availableSize) => new(16, 16);

    /// <summary>Draws the geometry scaled to the shorter side and centered in the control.</summary>
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var side = Math.Min(Bounds.Width, Bounds.Height);
        if (Data is null || side <= 0)
            return;

        var scale = side / Grid;
        var matrix =
            Matrix.CreateScale(scale, scale)
            * Matrix.CreateTranslation((Bounds.Width - side) / 2, (Bounds.Height - side) / 2);
        using (context.PushTransform(matrix))
        {
            var pen = new Pen(
                Stroke,
                StrokeThickness / scale,
                lineCap: PenLineCap.Round,
                lineJoin: PenLineJoin.Round
            );
            context.DrawGeometry(null, pen, Data);
        }
    }
}
