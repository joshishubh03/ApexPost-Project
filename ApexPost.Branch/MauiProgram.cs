using ApexPost.Branch.Handlers;
using Microsoft.Maui.Controls.Xaml;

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
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // Handler mapper customisations (Entry, Picker, Button): platform code lives under #if in this class.
        HandlerCustomizations.Apply();

        return builder.Build();
    }
}
