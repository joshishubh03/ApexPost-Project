using System.Globalization;

namespace ApexPost.Branch.Converters;

/// <summary>
/// How full the bag is (scanned count / limit) → colour: green while there is room, amber from 80 %, red when full.
/// </summary>
public sealed class BagFillToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        double fill when fill >= 1 => Color.FromArgb("#C62828"),
        double fill when fill >= 0.8 => Color.FromArgb("#B26A00"),
        _ => Color.FromArgb("#2E7D32")
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
