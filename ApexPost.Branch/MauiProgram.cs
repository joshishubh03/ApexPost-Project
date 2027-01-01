using ApexPost.Branch.Handlers;
using CommunityToolkit.Maui;
using Microsoft.Maui.Controls.Xaml;
using Microsoft.Maui.LifecycleEvents;
#if ANDROID
using Plugin.Firebase.Core.Platforms.Android;
#endif
using ZXing.Net.Maui.Controls;

// XAML compilation (XamlC): every XAML file is compiled to IL at build time instead of being parsed at run time.
[assembly: XamlCompilation(XamlCompilationOptions.Compile)]

namespace ApexPost.Branch;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            // Toolkit behaviors, converters and FileSaver.
            .UseMauiCommunityToolkit()
            // ZXing camera view (decision D1).
            .UseBarcodeReader()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // Week 10 (Part A): Firebase is initialised once, in the Android OnCreate lifecycle hook (DeviceHubApp Firebase
        // lab). The activity locator lets the plugin reach the current activity later. Windows has no Firebase.
        builder.ConfigureLifecycleEvents(events =>
        {
#if ANDROID
            events.AddAndroid(android => android.OnCreate((activity, _) =>
            {
                try
                {
                    CrossFirebase.Initialize(activity, () => Platform.CurrentActivity ?? activity);
                }
                catch (Exception)
                {
                    // No google-services.json in this build: the app runs without push; Settings shows "No token".
                }
            }));
#endif
        });

        // Handler mapper customisations (Entry, Picker, Button, Editor): platform code lives under #if in this class.
        HandlerCustomizations.Apply();

        return builder.Build();
    }
}
