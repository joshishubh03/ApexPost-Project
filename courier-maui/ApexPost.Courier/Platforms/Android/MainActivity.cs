using Android.App;
using Android.Content.PM;

namespace ApexPost.Courier;

/// <summary>
/// Legacy: FormsAppCompatActivity with Xamarin.Essentials.Platform.Init, UserDialogs.Init, Forms.Init and
/// LoadApplication(new App()), plus an OnRequestPermissionsResult override for Essentials. .NET MAUI's
/// MauiAppCompatActivity does all of that; the app itself is built in MauiProgram.
/// </summary>
[Activity(Label = "ApexPost Courier",
          Theme = "@style/Maui.SplashTheme",
          MainLauncher = true,
          ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                                 ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
}
