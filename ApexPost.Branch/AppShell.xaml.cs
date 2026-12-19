using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// Pages need their ViewModel (and the services) through the constructor, which XAML cannot pass, so the
/// ContentTemplates are set here. Each page is created the first time its flyout item is opened.
/// </summary>
public partial class AppShell : Shell
{
    public AppShell(AppServices services)
    {
        InitializeComponent();
        BindingContext = new ShellViewModel(services);

        DashboardContent.ContentTemplate = new DataTemplate(() => new DashboardPage(new DashboardViewModel(services)));
        ShipmentsContent.ContentTemplate = new DataTemplate(() => new ShipmentsPage(new ShipmentsViewModel(services)));
        NewShipmentContent.ContentTemplate = new DataTemplate(() => new ShipmentEditPage(new ShipmentEditViewModel(services)));
        SettingsContent.ContentTemplate = new DataTemplate(() => new SettingsPage(new SettingsViewModel(services)));
    }
}
