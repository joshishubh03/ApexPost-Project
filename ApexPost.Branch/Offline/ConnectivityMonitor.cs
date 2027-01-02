using ApexPost.Branch.Models;

namespace ApexPost.Branch.Offline;

/// <summary>
/// Week 10 (OF4, PN6): watches Connectivity.ConnectivityChanged. Going offline and coming back each add an app
/// notification; coming back also starts the outbox sender.
/// </summary>
public sealed class ConnectivityMonitor : IDisposable
{
    private readonly IConnectivity connectivity;
    private readonly NotificationCenter notifications;
    private bool wasOnline;

    public ConnectivityMonitor(IConnectivity connectivity, NotificationCenter notifications)
    {
        this.connectivity = connectivity;
        this.notifications = notifications;
        wasOnline = IsOnline;
        connectivity.ConnectivityChanged += OnConnectivityChanged;
    }

    /// <summary>Raised when internet access comes back.</summary>
    public event EventHandler? CameOnline;

    /// <summary>Raised whenever the online state changes (for "Offline" labels).</summary>
    public event EventHandler? StateChanged;

    public bool IsOnline => connectivity.NetworkAccess == NetworkAccess.Internet;

    public void Dispose() => connectivity.ConnectivityChanged -= OnConnectivityChanged;

    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e)
    {
        var online = e.NetworkAccess == NetworkAccess.Internet;
        if (online == wasOnline)
        {
            return;
        }

        wasOnline = online;
        MainThread.BeginInvokeOnMainThread(() => StateChanged?.Invoke(this, EventArgs.Empty));
        if (online)
        {
            notifications.Add("Back online", "The connection is back. Waiting changes are being sent.", NotificationSource.App);
            CameOnline?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            notifications.Add("You are offline", "Changes are saved on this phone and sent when the connection returns.", NotificationSource.App);
        }
    }
}
