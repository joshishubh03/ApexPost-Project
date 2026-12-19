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

    public DateTime CreatedLocal => CreatedAtUtc.LocalDateTime;

    public DateTime UpdatedLocal => UpdatedAtUtc.LocalDateTime;

    public string StatusText => ShipmentStatusInfo.ToDisplayText(Status);
}
