using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Views;

/// <summary>
/// Legacy: <c>BindingContext = new DeliveriesViewModel()</c> and a Device.RuntimePlatform check for iOS padding.
/// Now the view model comes from DI and the iOS check is gone (Android and Windows only; Shell handles the status bar).
/// </summary>
public partial class DeliveriesPage : ContentPage
{
    private readonly DeliveriesViewModel viewModel;

    public DeliveriesPage(DeliveriesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        viewModel.StartClock(Dispatcher);
        if (viewModel.Deliveries.Count == 0)
        {
            viewModel.LoadCommand.Execute(null);
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        viewModel.StopClock();
    }

    /// <summary>The page is being torn down (its handler goes away): unregister the view model's message recipient.</summary>
    protected override void OnHandlerChanging(HandlerChangingEventArgs args)
    {
        base.OnHandlerChanging(args);
        if (args.NewHandler is null)
        {
            viewModel.Dispose();
        }
    }
}
