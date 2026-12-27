namespace ApexPost.Branch.Models;

/// <summary>
/// One location reading and how it was obtained, so the screen can show it and the measurements list can record it
/// (decision D3: time to fix and accuracy at Medium / High).
/// </summary>
public sealed class LocationFix
{
    public required GeoPoint Point { get; init; }

    /// <summary>Accuracy reported by the device, in metres (null when the platform does not report it).</summary>
    public double? AccuracyMetres { get; init; }

    /// <summary>When the device took the reading (local time).</summary>
    public DateTime TakenAtLocal { get; init; }

    /// <summary>How long the request took.</summary>
    public TimeSpan Elapsed { get; init; }

    /// <summary>"Medium" or "High".</summary>
    public string AccuracySetting { get; init; } = string.Empty;

    /// <summary>True when this is the last known location, not a new fix.</summary>
    public bool IsLastKnown { get; init; }
}
