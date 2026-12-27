using ApexPost.Branch.Config;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// Creates the app's services once and passes them to ViewModels through constructors (no DI container).
/// The window starts on the sign-in page; after sign-in its root becomes AppShell; sign-out or any 401 puts the
/// sign-in page back.
/// </summary>
public partial class App : Application
{
    private readonly AppServices services;
    private Window? window;

    public App()
    {
        InitializeComponent();

        // Week 7 ran on sample data; Week 8 switches to the live API. This line is the only change:
        //   IShipmentDataService data = new InMemoryShipmentDataService();
        // Week 9: "dotnet build -p:BranchSampleData=true" builds a sample-data version for a phone that cannot reach
        // the development API (sign in with demo / demo-password).
#if SAMPLE_DATA
        IShipmentDataService data = new InMemoryShipmentDataService();
#else
        IShipmentDataService data = new ApiShipmentDataService(ApiConfig.BaseAddress, ApiConfig.Timeout);
#endif

        var session = new AppSession();
        var themes = new ThemeManager();
        services = new AppServices(data, session, themes);
        themes.Initialize(this);

        session.Started += (_, _) => MainThread.BeginInvokeOnMainThread(() => SetRoot(new AppShell(services)));
        session.Ended += (_, message) => MainThread.BeginInvokeOnMainThread(() =>
        {
            services.Data.SignOut();
            services.Bags.Reset();
            SetRoot(CreateSignInPage(message));
        });

        // Week 9 (decision D2): intake photos older than the kept period are deleted at start-up.
        _ = services.Intake.DeleteOldPhotosAsync(services.Settings.KeepPhotosDays);
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        window = new Window(CreateSignInPage(null)) { Title = "ApexPost Branch" };
        return window;
    }

    private SignInPage CreateSignInPage(string? message) => new(new SignInViewModel(services, message));

    private void SetRoot(Page page)
    {
        if (window is not null)
        {
            window.Page = page;
        }
    }
}
