using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>CSV row state → colour of its state pill (white text on top, the same in both themes).</summary>
public sealed class CsvRowStateToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        CsvRowState.Invalid => Color.FromArgb("#C62828"),
        CsvRowState.Ready => Color.FromArgb("#5F6B7A"),
        CsvRowState.Importing => Color.FromArgb("#1F6FB2"),
        CsvRowState.Created => Color.FromArgb("#2E7D32"),
        CsvRowState.Queued => Color.FromArgb("#1F6FB2"),
        CsvRowState.Rejected => Color.FromArgb("#B26A00"),
        CsvRowState.Conflict => Color.FromArgb("#6A4FB3"),
        CsvRowState.Failed => Color.FromArgb("#8C1D18"),
        _ => Color.FromArgb("#8A96A6")
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
