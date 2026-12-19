namespace ApexPost.Courier.Services;

/// <summary>Reads and changes the app's light / dark theme. An interface, so ViewModels never touch Application.Current.</summary>
public interface IThemeService
{
    /// <summary>The theme the user chose. <see cref="AppTheme.Unspecified"/> means "follow the system".</summary>
    AppTheme Current { get; }

    void Apply(AppTheme theme);
}

/// <summary>Sets <see cref="Application.UserAppTheme"/> and remembers the choice in Preferences.</summary>
public sealed class MauiThemeService : IThemeService
{
    private const string PreferenceKey = "app_theme";

    public AppTheme Current => Application.Current?.UserAppTheme ?? AppTheme.Unspecified;

    public void Apply(AppTheme theme)
    {
        if (Application.Current is { } app)
        {
            app.UserAppTheme = theme;
        }

        Preferences.Default.Set(PreferenceKey, theme.ToString());
    }

    /// <summary>The theme saved last time, or "follow the system" when nothing was saved.</summary>
    public static AppTheme LoadSaved() =>
        Enum.TryParse(Preferences.Default.Get(PreferenceKey, nameof(AppTheme.Unspecified)), out AppTheme theme)
            ? theme
            : AppTheme.Unspecified;
}
