using System.Collections.ObjectModel;
using ApexPost.Courier.Messages;
using ApexPost.Courier.Models;
using ApexPost.Courier.Navigation;
using ApexPost.Courier.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace ApexPost.Courier.ViewModels;

/// <summary>
/// Today's deliveries. Legacy: a service-locator lookup for the device text, the old message centre for "delivery completed",
/// Device.StartTimer for the clock and Acr.UserDialogs for the loading dialog. Now everything arrives through the
/// constructor, the clock is an <see cref="IDispatcherTimer"/>, the message is a <see cref="DeliveryCompletedMessage"/>
/// and the spinner is the RefreshView bound to <see cref="IsRefreshing"/>.
/// </summary>
public sealed partial class DeliveriesViewModel : ObservableObject, IRecipient<DeliveryCompletedMessage>, IDisposable
{
    private readonly IDeliveryStore store;
    private readonly INavigationService navigation;
    private readonly IMessenger messenger;
    private readonly IConnectivity connectivity;
    private IDispatcherTimer? clock;

    public DeliveriesViewModel(
        IDeliveryStore store,
        INavigationService navigation,
        IMessenger messenger,
        IConnectivity connectivity,
        IDeviceInfoService deviceInfo)
    {
        this.store = store;
        this.navigation = navigation;
        this.messenger = messenger;
        this.connectivity = connectivity;

        DeviceDescription = deviceInfo.GetDeviceDescription();

        // Replaces the old message-centre Subscribe; unregistered in Dispose when the page is torn down.
        messenger.Register(this);
        connectivity.ConnectivityChanged += OnConnectivityChanged;
        UpdateConnectionText();
    }

    public ObservableCollection<Delivery> Deliveries { get; } = [];

    public string DeviceDescription { get; }

    public string RemainingText => $"{Deliveries.Count(d => !d.IsDelivered)} of {Deliveries.Count} still to deliver";

    [ObservableProperty]
    public partial string ClockText { get; set; } = DateTime.Now.ToString("HH:mm:ss");

    [ObservableProperty]
    public partial string ConnectionText { get; set; } = string.Empty;

    /// <summary>Bound to RefreshView.IsRefreshing (two-way: pulling down sets it and runs <see cref="LoadCommand"/>).</summary>
    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    /// <summary>Starts the live clock on the page's dispatcher (legacy: Device.StartTimer + Device.BeginInvokeOnMainThread).</summary>
    public void StartClock(IDispatcher dispatcher)
    {
        if (clock is not null)
        {
            clock.Start();
            return;
        }

        clock = dispatcher.CreateTimer();
        clock.Interval = TimeSpan.FromSeconds(1);
        // The dispatcher timer raises Tick on the UI thread, so no BeginInvokeOnMainThread is needed.
        clock.Tick += (_, _) => ClockText = DateTime.Now.ToString("HH:mm:ss");
        clock.Start();
    }

    public void StopClock() => clock?.Stop();

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        IsRefreshing = true;
        try
        {
            var items = await store.LoadTodayAsync();
            Deliveries.Clear();
            foreach (var item in items.OrderBy(d => d.DueBy))
            {
                Deliveries.Add(item);
            }

            OnPropertyChanged(nameof(RemainingText));
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task OpenDeliveryAsync(Delivery? delivery)
    {
        if (delivery is not null)
        {
            await navigation.OpenDeliveryAsync(delivery);
        }
    }

    /// <summary>Replaces the the old message centre callback: mark the row delivered and update the header.</summary>
    public void Receive(DeliveryCompletedMessage message)
    {
        var delivery = Deliveries.FirstOrDefault(d => d.TrackingNumber == message.Value);
        if (delivery is null)
        {
            return;
        }

        delivery.Status = Delivery.DeliveredStatus;
        OnPropertyChanged(nameof(RemainingText));
    }

    public void Dispose()
    {
        messenger.UnregisterAll(this);
        connectivity.ConnectivityChanged -= OnConnectivityChanged;
        clock?.Stop();
    }

    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e) =>
        MainThread.BeginInvokeOnMainThread(UpdateConnectionText);

    private void UpdateConnectionText() =>
        ConnectionText = connectivity.NetworkAccess == NetworkAccess.Internet ? "Online" : "Offline";
}
