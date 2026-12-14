using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ApexPost.Application.Diagnostics;

/// <summary>
/// Custom telemetry for the application layer (Week 6 A5). Uses only System.Diagnostics, so the Application project
/// takes no dependency on OpenTelemetry; the hosts collect this source and meter by name.
/// </summary>
public static class ApexPostDiagnostics
{
    /// <summary>Name of both the ActivitySource (custom spans) and the Meter (custom metrics).</summary>
    public const string SourceName = "ApexPost.Application";

    public static readonly ActivitySource ActivitySource = new(SourceName, "1.0.0");

    private static readonly Meter Meter = new(SourceName, "1.0.0");

    /// <summary>Scans received from courier devices, tagged with outcome = accepted | duplicate | rejected.</summary>
    public static readonly Counter<long> ScansUploaded = Meter.CreateCounter<long>(
        "apexpost.scans.uploaded", unit: "{scan}", description: "Scans received from courier devices, by outcome.");

    /// <summary>Number of scans in each upload batch.</summary>
    public static readonly Histogram<int> ScanBatchSize = Meter.CreateHistogram<int>(
        "apexpost.scans.batch_size", unit: "{scan}", description: "Number of scans in each upload batch.");
}
