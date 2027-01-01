using ApexPost.Courier.Navigation;
using ApexPost.Courier.Views;

namespace ApexPost.Courier;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // The details page is registered in MauiProgram, so Shell resolves it (and its view model) from DI.
        Routing.RegisterRoute(Routes.DeliveryDetails, typeof(DeliveryDetailsPage));
    }
}
