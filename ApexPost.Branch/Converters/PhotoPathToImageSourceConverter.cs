using System.Globalization;

namespace ApexPost.Branch.Converters;

/// <summary>Photo file path → ImageSource; a placeholder picture when there is no photo or the file is gone.</summary>
public sealed class PhotoPathToImageSourceConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string path && path.Length > 0 && File.Exists(path)
            ? ImageSource.FromFile(path)
            : ImageSource.FromFile("photo_placeholder.png");

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
