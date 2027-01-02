using ApexPost.Branch.Config;
using ApexPost.Branch.Controls;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Security;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// Creates the app's services once and passes them to ViewModels through constructors (no DI container).
/// The window starts on the sign-in page; after sign-in its root becomes AppShell; sign-out or any 401 puts the
/// sign-in page back. Week 10: a session saved in SecureStorage is resumed at start-up, also offline (SC1); the
/// outbox sender starts on resume; a tapped notification opens its shipment once the shell is showing (PN3).
/// </summary>
public partial class App : Application
{
    private readonly AppServices services;
    private Window? window;
    private bool hasPendingOpen;
    private string? pendingTrackingNumber;

    public App()
    {
        InitializeComponent();

        var tokens = new TokenStorageService();

        // Week 7 ran on sample data; Week 8 switched to the live API. Week 9: "dotnet build -p:BranchSampleData=true"
        // builds a sample-data version for a phone that cannot reach the development API (user "demo").
#if SAMPLE_DATA
        IShipmentDataService api = new InMemoryShipmentDataService();
#else
        IShipmentDataService api = new ApiShipmentDataService(ApiConfig.BaseAddress, ApiConfig.Timeout, tokens);
#endif

        var session = new AppSession();
        var themes = new ThemeManager();
        services = new AppServices(api, session, themes, tokens);
        themes.Initialize(this);

        // The banner and the bottom bar are XAML controls without constructors we control: they get the
        // notification list through these two static hooks (the one service-locator exception, WEEK10-DESIGN.md).
        NotificationBanner.Source = services.Notifications;
        NotificationBanner.OpenHandler = OpenNotificationAsync;
        BottomBar.Notifications = services.Notifications;

        session.Started += (_, _) => MainThread.BeginInvokeOnMainThread(() =>
        {
            SetRoot(new AppShell(services));
            services.Sender.Resume();
            OpenPendingTarget();
        });
        session.Ended += (_, message) => MainThread.BeginInvokeOnMainThread(() =>
        {
            services.Data.SignOut();
            services.Bags.Reset();
            SetRoot(CreateSignInPage(message));
        });

        // OF4: a 401 while sending pauses the outbox; the user signs in again and sending continues.
        services.Sender.SessionExpired += (_, _) => session.End(DataServiceException.Messages.SessionExpired);
        services.Push.OpenRequested += (_, trackingNumber) => RequestOpen(trackingNumber);

        _ = StartAsync();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // A saved session may already have been resumed (StartAsync) before the window exists.
        Page first = services.Session.User is not null ? new AppShell(services) : CreateSignInPage(services.Tokens.LastProblem);
        window = new Window(first) { Title = "ApexPost Branch" };

        // OF1: the database is closed when the app's window is destroyed on Windows (the process ends there). On
        // Android the system ends the process; every Couchbase save is already committed, so nothing is lost.
        if (DeviceInfo.Current.Platform == DevicePlatform.WinUI)
        {
            window.Destroying += (_, _) => services.Dispose();
        }

        return window;
    }

    protected override void OnStart()
    {
        // Firebase is initialised in the Android OnCreate lifecycle hook, which runs after the window is created:
        // posting to the main thread runs this after that hook.
        MainThread.BeginInvokeOnMainThread(async () => await services.Push.InitializeAsync());
        services.Sender.Trigger("app started", ignoreWait: true);
    }

    protected override void OnResume()
    {
        services.Notifications.IsForeground = true;
        services.Sender.Trigger("app resumed", ignoreWait: true);
    }

    protected override void OnSleep() => services.Notifications.IsForeground = false;

    private async Task StartAsync()
    {
        // SC1: old tokens in Preferences move to SecureStorage once. Week 9 intake records move into Couchbase once.
        await services.Tokens.MigrateFromPreferencesAsync();
        await services.Intake.ImportWeek9RecordsAsync();
        // Week 9 (D2): intake photos older than the kept period are deleted at start-up. Week 10 (D3): old cache too.
        await services.Intake.DeleteOldPhotosAsync(services.Settings.KeepPhotosDays);
        services.Offline.PruneCache(TimeSpan.FromDays(services.Settings.KeepCacheDays));

        // SC1/SC2: a saved, unexpired session opens the app directly, even in airplane mode. If SecureStorage fails
        // the stored values are cleared and the sign-in page stays, with a message.
        var stored = await services.Tokens.LoadAsync();
        if (stored is not null)
        {
            services.Session.Start(stored.ToUser());
        }
        else if (services.Tokens.LastProblem is { } problem && window?.Page is SignInPage)
        {
            MainThread.BeginInvokeOnMainThread(() => SetRoot(CreateSignInPage(problem)));
        }
    }

    private SignInPage CreateSignInPage(string? message) => new(new SignInViewModel(services, message));

    private void SetRoot(Page page)
    {
        if (window is not null)
        {
            window.Page = page;
        }
    }

    /// <summary>PN3: a tapped notification (or the banner) opens its shipment, or the Notifications page.</summary>
    private void RequestOpen(string? trackingNumber)
    {
        hasPendingOpen = true;
        pendingTrackingNumber = trackingNumber;
        if (services.Session.User is not null && window?.Page is AppShell)
        {
            OpenPendingTarget();
        }
    }

    private void OpenPendingTarget()
    {
        if (!hasPendingOpen)
        {
            return;
        }

        hasPendingOpen = false;
        var trackingNumber = pendingTrackingNumber;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                await Task.Delay(300); // let the shell finish its first layout
                await Shell.Current.GoToAsync(trackingNumber is null
                    ? $"//{Routes.Dashboard}/{Routes.Notifications}"
                    : $"//{Routes.Shipments}/{Routes.ShipmentDetails}?{Routes.Query.TrackingNumber}={Routes.Encode(trackingNumber)}");
            }
            catch (Exception)
            {
                // A navigation problem must not crash the app started from a notification.
            }
        });
    }

    private Task OpenNotificationAsync(AppNotification notification)
    {
        RequestOpen(notification.TrackingNumber);
        return Task.CompletedTask;
    }
}
