using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// Pages get their ViewModel (and the services) through the constructor, which XAML cannot pass, so the flyout
/// ContentTemplates are set here and the pushed pages are registered with a <see cref="PageRouteFactory"/>.
/// Week 9: every page below is reached only by URI (GoToAsync with query parameters); nothing is passed to a page
/// constructor except its own ViewModel.
/// </summary>
public partial class AppShell : Shell
{
    // Routes are global to the app; a second AppShell (after sign-out and sign-in) must not register them again.
    private static bool routesRegistered;

    public AppShell(AppServices services)
    {
        InitializeComponent();
        BindingContext = new ShellViewModel(services);

        DashboardContent.ContentTemplate = new DataTemplate(() => new DashboardPage(new DashboardViewModel(services)));
        ShipmentsContent.ContentTemplate = new DataTemplate(() => new ShipmentsPage(new ShipmentsViewModel(services)));
        NewShipmentContent.ContentTemplate = new DataTemplate(() => new ShipmentEditPage(new ShipmentEditViewModel(services)));
        SettingsContent.ContentTemplate = new DataTemplate(() => new SettingsPage(new SettingsViewModel(services)));

        RegisterRoutes(services);
    }

    private static void RegisterRoutes(AppServices services)
    {
        if (routesRegistered)
        {
            return;
        }

        routesRegistered = true;
        Register(Routes.ShipmentDetails, () => new ShipmentDetailsPage(new ShipmentDetailsViewModel(services)));
        Register(Routes.ShipmentEdit, () => new ShipmentEditPage(new ShipmentEditViewModel(services)));
        Register(Routes.Scanner, () => new ScannerPage(new ScannerViewModel(services)));
        Register(Routes.Intake, () => new IntakePage(new IntakeViewModel(services)));
        Register(Routes.DispatchBag, () => new DispatchBagPage(new DispatchBagViewModel(services)));
        Register(Routes.BagSummary, () => new BagSummaryPage(new BagSummaryViewModel(services)));
        Register(Routes.Label, () => new LabelPage(new LabelViewModel(services)));
        Register(Routes.CsvImport, () => new CsvImportPage(new CsvImportViewModel(services)));
        Register(Routes.BranchFinder, () => new BranchFinderPage(new BranchFinderViewModel(services)));
        Register(Routes.DayReport, () => new DayReportPage(new DayReportViewModel(services)));
        // Week 10
        Register(Routes.Notifications, () => new NotificationsPage(new NotificationsViewModel(services)));
        Register(Routes.Outbox, () => new OutboxPage(new OutboxViewModel(services)));
    }

    private static void Register(string route, Func<Page> create) =>
        Routing.RegisterRoute(route, new PageRouteFactory(create));
}
