namespace ApexPost.Branch.Models;

/// <summary>One scan in a shipment's history.</summary>
public sealed class ScanEntry
{
    public string ScanType { get; init; } = string.Empty;

    public string Location { get; init; } = string.Empty;

    public string CourierId { get; init; } = string.Empty;

    public DateTimeOffset ScannedAtUtc { get; init; }

    public string? Notes { get; init; }

    public string? SignatureName { get; init; }

    public DateTime ScannedLocal => ScannedAtUtc.LocalDateTime;

    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

    public bool HasSignature => !string.IsNullOrWhiteSpace(SignatureName);
}
