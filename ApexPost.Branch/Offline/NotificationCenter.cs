using ApexPost.Branch.Models;

namespace ApexPost.Branch.Offline;

/// <summary>
/// Week 10 (PN4-PN6): the in-app notification list. Firebase messages (PushService) and the app's own events
/// (outbox sender, connectivity) come in through <see cref="Add"/>: each one is saved in the Couchbase notifications
/// collection (last 50) and, when the app is in front, shown as the 4-second banner (<see cref="BannerRequested"/>).
/// The unread count on the bottom bar follows the collection through a change listener (OF7), not polling.
/// </summary>
public sealed class NotificationCenter
{
    private readonly INotificationRepository repository;

    public NotificationCenter(INotificationRepository repository)
    {
        this.repository = repository;
        UnreadCount = SafeUnreadCount();
        // One listener for the app's lifetime (this object is a singleton): keeps the bottom-bar badge current.
        repository.Listen(() => UnreadCount = SafeUnreadCount());
    }

    /// <summary>Raised on the UI thread for a notification that should appear as the in-app banner.</summary>
    public event EventHandler<AppNotification>? BannerRequested;

    /// <summary>Raised on the UI thread when the unread count changes.</summary>
    public event EventHandler? UnreadCountChanged;

    public int UnreadCount
    {
        get;
        private set
        {
            if (field != value)
            {
                field = value;
                UnreadCountChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>True while the app is in front (set by App on resume/stop); a banner only makes sense then.</summary>
    public bool IsForeground { get; set; } = true;

    public AppNotification Add(string title, string body, NotificationSource source, string? trackingNumber = null, bool showBanner = true)
    {
        var notification = new AppNotification
        {
            Title = title,
            Body = body,
            Source = source,
            TrackingNumber = string.IsNullOrWhiteSpace(trackingNumber) ? null : trackingNumber.Trim().ToUpperInvariant(),
            ReceivedAt = DateTimeOffset.Now
        };

        try
        {
            repository.Add(notification);
        }
        catch (Exception)
        {
            // The banner still shows even if the list could not be saved.
        }

        if (showBanner && IsForeground)
        {
            MainThread.BeginInvokeOnMainThread(() => BannerRequested?.Invoke(this, notification));
        }

        return notification;
    }

    public IReadOnlyList<AppNotification> GetAll() => repository.GetAll();

    public void MarkRead(string id) => repository.MarkRead(id);

    public void MarkAllRead() => repository.MarkAllRead();

    public void Clear() => repository.Clear();

    public IDisposable Listen(Action changed) => repository.Listen(changed);

    private int SafeUnreadCount()
    {
        try
        {
            return repository.UnreadCount;
        }
        catch (Exception)
        {
            return 0;
        }
    }
}
