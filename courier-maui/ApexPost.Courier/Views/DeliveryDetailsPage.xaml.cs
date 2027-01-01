using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Views;

/// <summary>Legacy: <c>new DeliveryDetailsPage(delivery)</c> with <c>new DeliveryDetailsViewModel(delivery)</c>. Now both come from DI.</summary>
public partial class DeliveryDetailsPage : ContentPage
{
    public DeliveryDetailsPage(DeliveryDetailsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
