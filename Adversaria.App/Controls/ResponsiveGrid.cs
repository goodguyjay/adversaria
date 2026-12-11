using Avalonia;
using Avalonia.Controls;

namespace Adversaria.App.Controls;

/// <summary>
/// Lays children out in as many equal columns as fit at <see cref="MinItemWidth"/>, stretching every
/// column to use the full width (like CSS <c>repeat(autofill, minmax(min, 1fr))</c>), so a page never
/// leaves an empty strip on the right. Row height follows the tallest child in the row.
/// </summary>
public sealed class ResponsiveGrid : Panel
{
    public static readonly StyledProperty<double> MinItemWidthProperty = AvaloniaProperty.Register<
        ResponsiveGrid,
        double
    >(nameof(MinItemWidth), 200);

    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<
        ResponsiveGrid,
        double
    >(nameof(Spacing), 24);

    /// <summary>Registers which property changes affect layout or rendering.</summary>
    static ResponsiveGrid()
    {
        AffectsMeasure<ResponsiveGrid>(MinItemWidthProperty, SpacingProperty);
    }

    /// <summary>The narrowest a column may get before an item moves to the next row.</summary>
    public double MinItemWidth
    {
        get => GetValue(MinItemWidthProperty);
        set => SetValue(MinItemWidthProperty, value);
    }

    /// <summary>The gap between columns and between rows.</summary>
    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <summary>Works out the column count and column width for a given available width.</summary>
    public static (int Columns, double ItemWidth) Compute(
        double available,
        double minItemWidth,
        double spacing
    )
    {
        if (double.IsInfinity(available) || available <= 0)
            return (1, Math.Max(minItemWidth, 0));

        var columns = Math.Max(
            1,
            (int)Math.Floor((available + spacing) / (minItemWidth + spacing))
        );
        return (columns, (available - spacing * (columns - 1)) / columns);
    }

    /// <summary>Measures each row at its column width and sums the row heights.</summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        var (columns, itemWidth) = Compute(availableSize.Width, MinItemWidth, Spacing);
        var visible = Children.Where(c => c.IsVisible).ToList();
        var height = 0.0;
        for (var start = 0; start < visible.Count; start += columns)
        {
            var rowHeight = 0.0;
            foreach (var child in visible.Skip(start).Take(columns))
            {
                child.Measure(new Size(itemWidth, double.PositiveInfinity));
                rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            }

            height += rowHeight + (start > 0 ? Spacing : 0);
        }

        var width = double.IsInfinity(availableSize.Width)
            ? columns * itemWidth + (columns - 1) * Spacing
            : availableSize.Width;
        return new Size(width, height);
    }

    /// <summary>Places each child in its column, row by row.</summary>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var (columns, itemWidth) = Compute(finalSize.Width, MinItemWidth, Spacing);
        var visible = Children.Where(c => c.IsVisible).ToList();
        var y = 0.0;
        for (var start = 0; start < visible.Count; start += columns)
        {
            var row = visible.Skip(start).Take(columns).ToList();
            var rowHeight = row.Max(c => c.DesiredSize.Height);
            for (var i = 0; i < row.Count; i++)
                row[i].Arrange(new Rect(i * (itemWidth + Spacing), y, itemWidth, rowHeight));

            y += rowHeight + Spacing;
        }

        return finalSize;
    }
}
