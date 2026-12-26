using System.Globalization;

namespace ApexPost.Branch.Converters;

/// <summary>Metres → "850 m", "2.4 km" or "145 km"; "distance unknown" without a location.</summary>
public sealed class DistanceToTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        double metres when metres < 1000 => string.Create(culture, $"{metres:0} m"),
        double metres when metres < 100_000 => string.Create(culture, $"{metres / 1000:0.0} km"),
        double metres => string.Create(culture, $"{metres / 1000:0} km"),
        _ => "distance unknown"
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
