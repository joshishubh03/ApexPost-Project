using ApexPost.Courier.Navigation;
using ApexPost.Courier.Services;
using ApexPost.Courier.ViewModels;
using ApexPost.Courier.Views;
using CommunityToolkit.Maui;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;

namespace ApexPost.Courier;

/// <summary>
/// Week 10 Part F: every service, view model and page is registered here and handed out by the standard .NET
/// IServiceProvider through constructors. This replaces the legacy service locator (Get calls and assembly Dependency attributes).
/// The lifetime of each registration is explained in WEEK10-DESIGN.md (F-4).
/// </summary>
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            // Replaces the old community toolkit: behaviors, converters and the toast used by ToastService.
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // Platform services (the three former service-locator interfaces). One object each for the whole app:
        // they hold no per-page state. The platform-specific parts are partial classes under Platforms/.
        builder.Services.AddSingleton<IToastService, ToastService>();
        builder.Services.AddSingleton<IDeviceInfoService, DeviceInfoService>();
        builder.Services.AddSingleton<IFileShareService, FileShareService>();

        // .NET MAUI's own APIs, injected instead of the static Essentials classes.
        builder.Services.AddSingleton(DeviceInfo.Current);
        builder.Services.AddSingleton(Connectivity.Current);
        builder.Services.AddSingleton(Share.Default);
        builder.Services.AddSingleton(FileSystem.Current);

        // App services.
        builder.Services.AddSingleton<IDeliveryStore, DeliveryStore>();
        builder.Services.AddSingleton<INavigationService, ShellNavigationService>();
        // Replaces the old message centre. The default WeakReferenceMessenger holds recipients weakly.
        builder.Services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);

        // Shell and pages. Shell creates the pages through this container (ContentTemplate and registered routes).
        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddTransient<DeliveriesPage>();
        builder.Services.AddTransient<DeliveriesViewModel>();
        builder.Services.AddTransient<DeliveryDetailsPage>();
        builder.Services.AddTransient<DeliveryDetailsViewModel>();

        return builder.Build();
    }
}
