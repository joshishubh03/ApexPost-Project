using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Views;

/// <summary>Legacy: the list page created this page and its view model itself, passing the delivery. Now both come from DI.</summary>
public partial class DeliveryDetailsPage : ContentPage
{
    public DeliveryDetailsPage(DeliveryDetailsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
