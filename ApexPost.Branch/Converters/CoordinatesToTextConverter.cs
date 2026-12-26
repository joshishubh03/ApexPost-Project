using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>GeoPoint → "18.5204° N, 73.8567° E" (4 decimals ≈ 11 m).</summary>
public sealed class CoordinatesToTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is GeoPoint point ? Format(point) : "No location";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    public static string Format(GeoPoint point) => string.Create(CultureInfo.InvariantCulture,
        $"{Math.Abs(point.Latitude):0.0000}° {(point.Latitude >= 0 ? "N" : "S")}, {Math.Abs(point.Longitude):0.0000}° {(point.Longitude >= 0 ? "E" : "W")}");
}
