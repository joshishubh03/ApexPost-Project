using System.Globalization;

namespace ApexPost.Branch.Converters;

/// <summary>True when the value is a non-empty string or any non-null object (shows field error labels only when needed).</summary>
public sealed class HasTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string text ? !string.IsNullOrWhiteSpace(text) : value is not null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
