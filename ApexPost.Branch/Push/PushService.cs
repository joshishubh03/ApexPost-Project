using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.Push;

/// <summary>
/// Week 10 (PN1-PN4): Firebase Cloud Messaging in the app. Messages are sent by hand from the Firebase Console; the
/// API sends nothing. The Android half (Platforms/Android/Push) talks to Plugin.Firebase; on Windows Firebase does
/// not run, so <see cref="IsSupported"/> is false and Settings says why. Every message received is added to the
/// in-app list through <see cref="NotificationCenter"/>.
/// The FCM token is kept in memory only: Settings shows its last 6 characters and "Copy token" puts it on the
/// clipboard for the Console's "Send test message". It is never logged.
/// </summary>
public sealed partial class PushService
{
    public const string TrackingNumberKey = "trackingNumber";
    public const string ShipmentChannelId = "shipment_updates";
    public const string AnnouncementChannelId = "branch_announcements";

    private readonly NotificationCenter notifications;
    private readonly AppSettings settings;
    private string? token;
    private string? subscribedTopic;

    public PushService(NotificationCenter notifications, AppSettings settings)
    {
        this.notifications = notifications;
        this.settings = settings;
    }

    /// <summary>Raised on the UI thread when the token, the topic or a message changes what Settings shows.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised on the UI thread when a tapped notification should open a page: a tracking number, or null for the Notifications page.</summary>
    public event EventHandler<string?>? OpenRequested;

    public bool IsSupported => PlatformIsSupported;

    public string UnsupportedReason => "Firebase messages are available on Android only. The Notifications page and the app's own notifications still work here.";

    /// <summary>"…a1b2c3" or a short state text.</summary>
    public string TokenTail => token is { Length: > 6 } value ? "…" + value[^6..] : LastError ?? "No token yet";

    public bool HasToken => !string.IsNullOrEmpty(token);

    public string? LastError { get; private set; }

    public string Topic => "branch-" + settings.BranchCode;

    public string TopicText => subscribedTopic is null ? "Not subscribed" : $"Subscribed to {subscribedTopic}";

    /// <summary>Called once at start-up: channels, events, and (if alerts were turned on before) the token.</summary>
    public async Task InitializeAsync()
    {
        if (!IsSupported)
        {
            return;
        }

        try
        {
            PlatformCreateChannels();
            PlatformAttachEvents();
            if (settings.AlertsEnabled)
            {
                await RefreshTokenAsync();
            }
        }
        catch (Exception exception)
        {
            SetError("Firebase could not start: " + exception.GetType().Name);
        }
    }

    /// <summary>PN2: turning alerts on asks for POST_NOTIFICATIONS (Android 13+) now, not at launch.</summary>
    public async Task<PermissionOutcome> EnableAlertsAsync(PermissionGate gate)
    {
        var outcome = await gate.RequestNotificationsAsync();
        settings.AlertsEnabled = outcome == PermissionOutcome.Granted;
        if (settings.AlertsEnabled && IsSupported)
        {
            await RefreshTokenAsync();
        }

        RaiseStateChanged();
        return outcome;
    }

    public async Task DisableAlertsAsync()
    {
        settings.AlertsEnabled = false;
        if (IsSupported && subscribedTopic is not null)
        {
            await UnsubscribeAsync();
        }

        RaiseStateChanged();
    }

    /// <summary>PN1: CheckIfValidAsync (Play services present) raises TokenChanged with the token.</summary>
    public async Task RefreshTokenAsync()
    {
        if (!IsSupported)
        {
            return;
        }

        try
        {
            LastError = null;
            await PlatformCheckIfValidAsync();
            token ??= await PlatformGetTokenAsync();
            await ApplyTopicAsync();
        }
        catch (Exception exception)
        {
            SetError("No token: " + exception.GetType().Name);
        }

        RaiseStateChanged();
    }

    /// <summary>PN1: the Settings switch subscribes to or unsubscribes from branch-&lt;code&gt;.</summary>
    public async Task SetTopicEnabledAsync(bool enabled)
    {
        settings.BranchTopicEnabled = enabled;
        await ApplyTopicAsync();
        RaiseStateChanged();
    }

    public async Task<bool> CopyTokenAsync()
    {
        if (token is null)
        {
            return false;
        }

        await Clipboard.Default.SetTextAsync(token);
        return true;
    }

    private async Task ApplyTopicAsync()
    {
        if (!IsSupported || token is null)
        {
            return;
        }

        try
        {
            if (settings.BranchTopicEnabled && settings.AlertsEnabled)
            {
                if (subscribedTopic is not null && subscribedTopic != Topic)
                {
                    await UnsubscribeAsync();
                }

                await PlatformSubscribeAsync(Topic);
                subscribedTopic = Topic;
            }
            else if (subscribedTopic is not null)
            {
                await UnsubscribeAsync();
            }
        }
        catch (Exception exception)
        {
            SetError("Topic change failed: " + exception.GetType().Name);
        }
    }

    private async Task UnsubscribeAsync()
    {
        if (subscribedTopic is { } topic)
        {
            await PlatformUnsubscribeAsync(topic);
            subscribedTopic = null;
        }
    }

    /// <summary>A new token from Firebase (first start, reinstall, or Firebase rotating it).</summary>
    private void OnTokenChanged(string newToken)
    {
        token = newToken;
        LastError = null;
        _ = ApplyTopicAsync();
        RaiseStateChanged();
    }

    /// <summary>PN4/PN5: a message arrived while the app runs. It is saved and shown as the in-app banner.</summary>
    private void OnMessageReceived(string? title, string? body, IDictionary<string, string>? data)
    {
        var trackingNumber = data is not null && data.TryGetValue(TrackingNumberKey, out var value) ? value : null;
        notifications.Add(
            string.IsNullOrWhiteSpace(title) ? "ApexPost message" : title,
            body ?? string.Empty,
            NotificationSource.Firebase,
            trackingNumber,
            showBanner: true);
    }

    /// <summary>PN3: a notification was tapped in the shade (app in the background or closed).</summary>
    private void OnNotificationTapped(string? title, string? body, IDictionary<string, string>? data)
    {
        var trackingNumber = data is not null && data.TryGetValue(TrackingNumberKey, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value.Trim().ToUpperInvariant()
            : null;

        // A notification message tapped in the shade never went through OnMessageReceived, so save it now; a data
        // message shown by the app was saved when it arrived. Either way it is read, since it was opened.
        var shownTitle = string.IsNullOrWhiteSpace(title) ? "ApexPost message" : title;
        var existing = notifications.GetAll().FirstOrDefault(item => item.Source == NotificationSource.Firebase &&
            item.Title == shownTitle && item.Body == (body ?? string.Empty) && item.ReceivedAt > DateTimeOffset.Now.AddHours(-12));
        var saved = existing ?? notifications.Add(shownTitle, body ?? string.Empty, NotificationSource.Firebase, trackingNumber, showBanner: false);
        notifications.MarkRead(saved.Id);
        MainThread.BeginInvokeOnMainThread(() => OpenRequested?.Invoke(this, trackingNumber));
    }

    private void SetError(string message)
    {
        LastError = message;
        RaiseStateChanged();
    }

    private void RaiseStateChanged() => MainThread.BeginInvokeOnMainThread(() => StateChanged?.Invoke(this, EventArgs.Empty));

    private partial bool PlatformIsSupported { get; }

    private partial void PlatformCreateChannels();

    private partial void PlatformAttachEvents();

    private partial Task PlatformCheckIfValidAsync();

    private partial Task<string?> PlatformGetTokenAsync();

    private partial Task PlatformSubscribeAsync(string topic);

    private partial Task PlatformUnsubscribeAsync(string topic);
}
