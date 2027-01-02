using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Week 10 (OF3, OF4, OF6): the outbox. "Waiting to send (n)", Send now, and every entry with its state. A conflict
/// (409) shows both versions and lets the user keep the server's version or send theirs again; a Failed entry (400)
/// shows the reason and can be tried again or discarded. The list follows the outbox collection through a change
/// listener that exists only while the page is open (OF7).
/// </summary>
public sealed partial class OutboxViewModel(AppServices services) : ViewModelBase(services)
{
    private IDisposable? listener;

    public ObservableCollection<OutboxEntry> Entries { get; } = [];

    [ObservableProperty]
    public partial string WaitingText { get; private set; } = "Waiting to send (0)";

    [ObservableProperty]
    public partial string SenderText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial int ConflictCount { get; private set; }

    public bool IsEmpty => Entries.Count == 0;

    public void Start()
    {
        listener ??= Services.Outbox.Listen(Reload);
        Services.Sender.StateChanged += OnSenderChanged;
        Services.Network.StateChanged += OnSenderChanged;
        Reload();
    }

    public void Stop()
    {
        listener?.Dispose();
        listener = null;
        Services.Sender.StateChanged -= OnSenderChanged;
        Services.Network.StateChanged -= OnSenderChanged;
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task SendNowAsync()
    {
        ErrorMessage = null;
        if (!Services.Network.IsOnline)
        {
            ErrorMessage = "You are offline. The changes are sent as soon as the connection returns.";
            return;
        }

        var sent = await Services.Sender.SendPendingAsync("Send now", ignoreWait: true);
        if (sent == 0 && Services.Outbox.WaitingCount > 0 && !Services.Sender.IsPaused)
        {
            ErrorMessage = "Nothing could be sent yet; the next try happens automatically.";
        }
    }

    [RelayCommand]
    private async Task KeepServerAsync(OutboxEntry? entry)
    {
        if (entry is not null)
        {
            await Services.Offline.KeepServerVersionAsync(entry);
        }
    }

    [RelayCommand]
    private void SendMineAgain(OutboxEntry? entry)
    {
        if (entry is not null)
        {
            Services.Offline.SendMineAgain(entry);
        }
    }

    [RelayCommand]
    private void TryAgain(OutboxEntry? entry)
    {
        if (entry is not null)
        {
            Services.Outbox.Retry(entry);
        }
    }

    private void OnSenderChanged(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(UpdateSenderText);

    private void Reload()
    {
        var all = Services.Outbox.GetAll();
        Entries.Clear();
        foreach (var entry in all.OrderBy(entry => entry.State == OutboxState.Waiting).ThenBy(entry => entry.CreatedAt))
        {
            Entries.Add(entry);
        }

        WaitingText = $"Waiting to send ({all.Count(entry => entry.State == OutboxState.Waiting)})";
        ConflictCount = all.Count(entry => entry.State == OutboxState.Conflict);
        OnPropertyChanged(nameof(IsEmpty));
        UpdateSenderText();
    }

    private void UpdateSenderText() => SenderText =
        !Services.Network.IsOnline ? "Offline: changes wait on this phone."
        : Services.Sender.IsPaused ? "Paused: sign in again to continue sending."
        : Services.Sender.IsSending ? "Sending…"
        : "Online";
}
