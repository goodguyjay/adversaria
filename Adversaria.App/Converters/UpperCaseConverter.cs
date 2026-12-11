using System.Globalization;
using Avalonia.Data.Converters;

namespace Adversaria.App.Converters;

/// <summary>Displays a string in upper case (Avalonia has no text-transform).</summary>
public sealed class UpperCaseConverter : IValueConverter
{
    public static UpperCaseConverter Instance { get; } = new();

    /// <summary>Upper-cases a string value for display.</summary>
    public object? Convert(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture
    ) => (value as string)?.ToUpperInvariant();

    /// <summary>One-way only.</summary>
    public object ConvertBack(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture
    ) => throw new NotSupportedException();
}
