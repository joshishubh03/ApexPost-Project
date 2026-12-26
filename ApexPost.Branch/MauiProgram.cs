using ApexPost.Branch.Handlers;
using CommunityToolkit.Maui;
using Microsoft.Maui.Controls.Xaml;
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

        // Handler mapper customisations (Entry, Picker, Button, Editor): platform code lives under #if in this class.
        HandlerCustomizations.Apply();

        return builder.Build();
    }
}
