using System.ComponentModel;
using System.Runtime.CompilerServices;
using ApexPost.Courier.Commands;
using ApexPost.Courier.Services;

namespace ApexPost.Courier.ViewModels;

/// <summary>
/// The System / Light / Dark switch. One <see cref="RelayCommand"/> for all three buttons: the CommandParameter
/// says which theme. CanExecute is false for the theme already in use, so that button shows as disabled.
/// </summary>
public sealed class ThemeViewModel : INotifyPropertyChanged
{
    private readonly IThemeService themes;

    public ThemeViewModel(IThemeService themes)
    {
        this.themes = themes;
        SetThemeCommand = new RelayCommand(execute: SetTheme, canExecute: parameter => ToTheme(parameter) is { } theme && theme != themes.Current);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public RelayCommand SetThemeCommand { get; }

    public string CurrentThemeText => themes.Current switch
    {
        AppTheme.Light => "Theme: Light",
        AppTheme.Dark => "Theme: Dark",
        _ => "Theme: System"
    };

    private void SetTheme(object? parameter)
    {
        if (ToTheme(parameter) is not { } theme)
        {
            return;
        }

        themes.Apply(theme);
        OnPropertyChanged(nameof(CurrentThemeText));
        SetThemeCommand.NotifyCanExecuteChanged();
    }

    /// <summary>"System", "Light" or "Dark" from the XAML CommandParameter.</summary>
    private static AppTheme? ToTheme(object? parameter) => parameter switch
    {
        "System" => AppTheme.Unspecified,
        "Light" => AppTheme.Light,
        "Dark" => AppTheme.Dark,
        _ => null
    };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
