using ApexPost.Branch.Resources.Styles;

namespace ApexPost.Branch.Services;

/// <summary>
/// Light / dark theme switched at run time. The theme colours live in LightTheme.xaml and DarkTheme.xaml with the
/// same keys; every page uses them through {DynamicResource}, so swapping the dictionary recolours the open pages
/// at once. The choice is remembered in Preferences.
/// </summary>
public sealed class ThemeManager
{
    public const string System = "System";
    public const string Light = "Light";
    public const string Dark = "Dark";
    private const string PreferenceKey = "branch_theme";

    public static IReadOnlyList<string> Choices { get; } = [System, Light, Dark];

    private Application? app;

    public string Current { get; private set; } = System;

    /// <summary>Applies the saved choice and follows the system theme while "System" is chosen.</summary>
    public void Initialize(Application application)
    {
        app = application;
        application.RequestedThemeChanged += (_, _) =>
        {
            if (Current == System)
            {
                ApplyDictionary(application);
            }
        };
        Apply(Preferences.Default.Get(PreferenceKey, System));
    }

    public void Apply(string choice)
    {
        if (app is null)
        {
            return;
        }

        Current = Choices.Contains(choice) ? choice : System;
        Preferences.Default.Set(PreferenceKey, Current);

        // UserAppTheme also switches the native parts (keyboard, scroll bars, system dialogs).
        app.UserAppTheme = Current switch
        {
            Light => AppTheme.Light,
            Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
        ApplyDictionary(app);
    }

    private static void ApplyDictionary(Application app)
    {
        var dark = app.RequestedTheme == AppTheme.Dark;
        var dictionaries = app.Resources.MergedDictionaries;
        var current = dictionaries.FirstOrDefault(dictionary => dictionary is LightTheme or DarkTheme);
        if ((dark && current is DarkTheme) || (!dark && current is LightTheme))
        {
            return;
        }

        if (current is not null)
        {
            dictionaries.Remove(current);
        }

        dictionaries.Add(dark ? new DarkTheme() : new LightTheme());
    }
}
