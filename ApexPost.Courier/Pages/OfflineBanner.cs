using ApexPost.Courier.Core.Resilience;
using ApexPost.Courier.Core.Sync;
using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Pages;

/// <summary>
/// Red banner shown while the circuit breaker is open ("Server unavailable – working offline") or the device has
/// no internet. Scans are still saved locally either way. What it shows, and the Dismiss button, come from
/// <see cref="OfflineBannerViewModel"/> through bindings (lab exercise 5: RelayCommand reused in another ViewModel).
/// </summary>
public sealed class OfflineBanner : ContentView
{
    private readonly ApiCircuitMonitor circuit;
    private readonly IConnectivityMonitor connectivity;
    private readonly OfflineBannerViewModel viewModel = new();

    public OfflineBanner(ApiCircuitMonitor circuit, IConnectivityMonitor connectivity)
    {
        this.circuit = circuit;
        this.connectivity = connectivity;
        BindingContext = viewModel;

        var text = new Label
        {
            TextColor = Colors.White,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalOptions = LayoutOptions.Center
        };
        text.SetBinding(Label.TextProperty, nameof(OfflineBannerViewModel.Message));

        var dismiss = new Button
        {
            Text = "Dismiss",
            BackgroundColor = Colors.Transparent,
            TextColor = Colors.White,
            BorderColor = Colors.White,
            BorderWidth = 1,
            Padding = new Thickness(10, 2)
        };
        dismiss.SetBinding(Button.CommandProperty, nameof(OfflineBannerViewModel.DismissCommand));

        this.SetBinding(IsVisibleProperty, nameof(OfflineBannerViewModel.IsShowing));

        var row = new Grid
        {
            ColumnSpacing = 8,
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }
        };
        row.Add(text, 0, 0);
        row.Add(dismiss, 1, 0);

        Content = new Border { BackgroundColor = Color.FromArgb("#B00020"), Padding = new Thickness(12, 8), StrokeThickness = 0, Content = row };

        circuit.StateChanged += (_, _) => MainThread.BeginInvokeOnMainThread(Refresh);
        connectivity.ConnectivityChanged += (_, _) => MainThread.BeginInvokeOnMainThread(Refresh);
        Refresh();
    }

    private void Refresh() => viewModel.Update(circuit.IsServerUnavailable, connectivity.IsOnline);
}
