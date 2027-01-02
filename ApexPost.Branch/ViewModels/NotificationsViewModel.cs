using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Offline;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Week 10 (PN5): the in-app notification list (Couchbase notifications collection, last 50), newest first, with
/// read and unread states, Mark all read and Clear. It works offline and on Windows. The list follows the collection
/// through a change listener started when the page appears and removed when it disappears (OF7).
/// </summary>
public sealed partial class NotificationsViewModel(AppServices services) : ViewModelBase(services)
{
    private IDisposable? listener;

    private NotificationCenter Center => Services.Notifications;

    public ObservableCollection<AppNotification> Items { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread))]
    public partial int UnreadCount { get; private set; }

    public bool HasUnread => UnreadCount > 0;

    public string UnreadText => UnreadCount == 1 ? "1 unread" : $"{UnreadCount} unread";

    public bool IsEmpty => Items.Count == 0;

    /// <summary>Shown on Windows, where Firebase does not run.</summary>
    public bool ShowFirebaseNote => !Services.Push.IsSupported;

    public string FirebaseNote => Services.Push.UnsupportedReason;

    public void Start()
    {
        listener ??= Center.Listen(Reload);
        Reload();
    }

    public void Stop()
    {
        listener?.Dispose();
        listener = null;
    }

    [RelayCommand]
    private async Task OpenAsync(AppNotification? notification)
    {
        if (notification is null)
        {
            return;
        }

        Center.MarkRead(notification.Id);
        if (notification.TrackingNumber is { } trackingNumber)
        {
            await GoToAsync($"{Routes.ShipmentDetails}?{Routes.Query.TrackingNumber}={Routes.Encode(trackingNumber)}");
        }
    }

    [RelayCommand]
    private void MarkAllRead() => Center.MarkAllRead();

    [RelayCommand]
    private void Clear() => Center.Clear();

    private void Reload()
    {
        try
        {
            var all = Center.GetAll();
            Items.Clear();
            foreach (var item in all)
            {
                Items.Add(item);
            }

            UnreadCount = all.Count(item => item.IsUnread);
            OnPropertyChanged(nameof(UnreadText));
            OnPropertyChanged(nameof(IsEmpty));
        }
        catch (Exception exception)
        {
            ErrorMessage = $"The notification list could not be read: {exception.Message}";
        }
    }
}
