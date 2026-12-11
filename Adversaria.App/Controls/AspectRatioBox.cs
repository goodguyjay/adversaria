using Avalonia;
using Avalonia.Controls;

namespace Adversaria.App.Controls;

/// <summary>A decorator whose height is always <see cref="Ratio"/> times its width (2:3 book covers use 1.5).</summary>
public sealed class AspectRatioBox : Decorator
{
    public static readonly StyledProperty<double> RatioProperty = AvaloniaProperty.Register<
        AspectRatioBox,
        double
    >(nameof(Ratio), 1.5);

    /// <summary>Registers which property changes affect layout or rendering.</summary>
    static AspectRatioBox()
    {
        AffectsMeasure<AspectRatioBox>(RatioProperty);
    }

    /// <summary>Height divided by width.</summary>
    public double Ratio
    {
        get => GetValue(RatioProperty);
        set => SetValue(RatioProperty, value);
    }

    /// <summary>Takes the offered width and derives the height from it.</summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        var size = new Size(width, width * Ratio);
        Child?.Measure(size);
        return size;
    }

    /// <summary>Gives the child exactly the box.</summary>
    protected override Size ArrangeOverride(Size finalSize)
    {
        Child?.Arrange(new Rect(finalSize));
        return finalSize;
    }
}
