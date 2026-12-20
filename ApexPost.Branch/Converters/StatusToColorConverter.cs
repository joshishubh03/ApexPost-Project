using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>Shipment status → badge colour (same in light and dark themes; white text on top).</summary>
public sealed class StatusToColorConverter : IValueConverter
{
    public static Color ColorFor(ShipmentStatus status) => status switch
    {
        ShipmentStatus.Created => Color.FromArgb("#5F6B7A"),
        ShipmentStatus.PickedUp => Color.FromArgb("#6A4FB3"),
        ShipmentStatus.InTransit => Color.FromArgb("#1F6FB2"),
        ShipmentStatus.OutForDelivery => Color.FromArgb("#B26A00"),
        ShipmentStatus.Delivered => Color.FromArgb("#2E7D32"),
        ShipmentStatus.Failed => Color.FromArgb("#C62828"),
        _ => Colors.Gray
    };

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ShipmentStatus status ? ColorFor(status) : Colors.Gray;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
