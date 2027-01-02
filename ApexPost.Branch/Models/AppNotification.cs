using System.Text.Json.Serialization;

namespace ApexPost.Branch.Models;

/// <summary>Where a notification came from.</summary>
public enum NotificationSource
{
    /// <summary>A Firebase Cloud Messaging message sent from the Firebase Console (PN3/PN4).</summary>
    Firebase,

    /// <summary>The app's own event (PN6): changes sent, a failed or conflicting change, offline / back online.</summary>
    App
}

/// <summary>Week 10 (PN5): one entry of the in-app notification list, stored in the Couchbase notifications collection.</summary>
public sealed class AppNotification
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    /// <summary>The message's trackingNumber data key, when it has one: tapping opens that shipment.</summary>
    public string? TrackingNumber { get; set; }

    /// <summary>Firebase's own id, when Android passed it with a tapped message: tapping it again adds no second entry.</summary>
    public string? MessageId { get; set; }

    public NotificationSource Source { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    public bool IsRead { get; set; }

    [JsonIgnore]
    public bool IsUnread => !IsRead;

    [JsonIgnore]
    public string ReceivedText => ReceivedAt.LocalDateTime.ToString("dd MMM HH:mm");

    [JsonIgnore]
    public string SourceText => Source == NotificationSource.Firebase ? "Firebase message" : "ApexPost Branch";

    [JsonIgnore]
    public bool HasTrackingNumber => !string.IsNullOrEmpty(TrackingNumber);
}
