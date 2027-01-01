using System.Globalization;

namespace ApexPost.Courier.Converters;

/// <summary>Status badge colour. Legacy: Color.FromHex (obsolete in .NET MAUI); now Color.FromArgb.</summary>
public sealed class StatusToColorConverter : IValueConverter
{
    private static readonly Color Delivered = Color.FromArgb("#2E7D32");
    private static readonly Color Failed = Color.FromArgb("#C62828");
    private static readonly Color Pending = Color.FromArgb("#F2A900");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (value as string) switch
    {
        "Delivered" => Delivered,
        "Failed" => Failed,
        _ => Pending
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
