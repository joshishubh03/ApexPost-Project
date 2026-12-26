namespace ApexPost.Branch.Models;

/// <summary>
/// One measurement taken by the app (decode time, GPS fix, photo size), listed in Settings and exportable as CSV.
/// These are raw numbers for the decisions D1-D3; the app does not interpret them.
/// </summary>
public sealed class MeasurementEntry
{
    public DateTime TakenAtLocal { get; set; }

    /// <summary>"Decode", "GPS" or "Photo".</summary>
    public string Kind { get; set; } = string.Empty;

    public string Detail { get; set; } = string.Empty;
}
