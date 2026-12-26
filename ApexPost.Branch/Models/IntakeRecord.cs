namespace ApexPost.Branch.Models;

/// <summary>
/// A parcel received at the counter (UC2). The API has no intake endpoint and no photo upload, so the record and its
/// photo stay on the device (IntakeStore, under FileSystem.AppDataDirectory). WEEK9-DESIGN.md, "API gaps".
/// </summary>
public sealed class IntakeRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string TrackingNumber { get; set; } = string.Empty;

    public string City { get; set; } = string.Empty;

    public DateTime ReceivedAtLocal { get; set; }

    public ParcelCondition Condition { get; set; }

    public string? Notes { get; set; }

    /// <summary>Full path of the photo under AppDataDirectory, or null (no photo, or deleted after the kept period).</summary>
    public string? PhotoPath { get; set; }

    public long? PhotoBytes { get; set; }

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public double? AccuracyMetres { get; set; }

    public DateTime? LocationTakenAtLocal { get; set; }

    /// <summary>True when the tracking number on the parcel was scanned and matched the shipment.</summary>
    public bool LabelScanned { get; set; }

    public GeoPoint? Location => Latitude is { } latitude && Longitude is { } longitude ? new GeoPoint(latitude, longitude) : null;

    public bool HasPhoto => !string.IsNullOrEmpty(PhotoPath) && File.Exists(PhotoPath);

    public bool HasLocation => Location is not null;

    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

    public string PhotoText => HasPhoto ? "Yes" : "No";

    public string AccuracyText => AccuracyMetres is { } metres ? $"±{metres:0} m" : string.Empty;
}
