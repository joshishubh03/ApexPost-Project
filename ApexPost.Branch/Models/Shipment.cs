namespace ApexPost.Branch.Models;

/// <summary>A shipment as the app shows it. Plain data: no UI and no rules.</summary>
public sealed class Shipment
{
    public string TrackingNumber { get; init; } = string.Empty;

    public ShipmentStatus Status { get; init; }

    public decimal WeightKg { get; init; }

    public string RecipientName { get; init; } = string.Empty;

    public string RecipientPhone { get; init; } = string.Empty;

    public string RecipientAddress { get; init; } = string.Empty;

    public string City { get; init; } = string.Empty;

    /// <summary>"InTransit at Hub North", or null before the first scan.</summary>
    public string? LatestScan { get; init; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset UpdatedAtUtc { get; init; }

    /// <summary>Week 10: the API's row version, sent back as If-Match with an offline status change.</summary>
    public string? Version { get; init; }

    /// <summary>Week 10: created or changed on this device and not yet confirmed by the API (outbox entry waiting).</summary>
    public bool IsPendingSync { get; init; }

    /// <summary>Week 10 (OF2): when this phone last got the shipment from the API ("Last updated").</summary>
    public DateTimeOffset? RefreshedAt { get; init; }

    public string SyncText => IsPendingSync ? "Waiting to send" : string.Empty;

    public DateTime CreatedLocal => CreatedAtUtc.LocalDateTime;

    public DateTime UpdatedLocal => UpdatedAtUtc.LocalDateTime;

    public string StatusText => ShipmentStatusInfo.ToDisplayText(Status);

    /// <summary>A copy with some values changed (the model is immutable).</summary>
    public static Shipment CopyOf(Shipment source, bool? pending = null, ShipmentStatus? status = null, string? phone = null,
        DateTimeOffset? updatedAtUtc = null, DateTimeOffset? refreshedAt = null) => new()
    {
        TrackingNumber = source.TrackingNumber,
        Status = status ?? source.Status,
        WeightKg = source.WeightKg,
        RecipientName = source.RecipientName,
        RecipientPhone = phone ?? source.RecipientPhone,
        RecipientAddress = source.RecipientAddress,
        City = source.City,
        LatestScan = source.LatestScan,
        CreatedAtUtc = source.CreatedAtUtc,
        UpdatedAtUtc = updatedAtUtc ?? source.UpdatedAtUtc,
        Version = source.Version,
        IsPendingSync = pending ?? source.IsPendingSync,
        RefreshedAt = refreshedAt ?? source.RefreshedAt
    };
}
