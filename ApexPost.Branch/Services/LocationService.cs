using System.Diagnostics;
using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// One GPS reading with the accuracy and timeout chosen in Settings (decision D3). Measures how long the fix took and
/// records it in the measurements list. Returns null when there is no fix; the reason is in <see cref="LastProblem"/>.
/// </summary>
public sealed class LocationService(AppSettings settings, MeasurementLog measurements)
{
    /// <summary>Why the last request returned null (shown to the user).</summary>
    public string? LastProblem { get; private set; }

    public async Task<LocationFix?> GetFixAsync(CancellationToken cancellationToken = default)
    {
        LastProblem = null;
        var accuracyName = settings.GpsAccuracy;
        var accuracy = accuracyName == AppSettings.AccuracyMedium ? GeolocationAccuracy.Medium : GeolocationAccuracy.High;
        var timeout = TimeSpan.FromSeconds(settings.GpsTimeoutSeconds);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var location = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(accuracy, timeout), cancellationToken);
            stopwatch.Stop();
            if (location is not null)
            {
                var fix = ToFix(location, stopwatch.Elapsed, accuracyName, isLastKnown: false);
                // Android can answer at once with a reading it already had (often a ±100 m network fix);
                // the age of the reading shows whether this was a new fix or a cached one.
                var age = DateTimeOffset.Now - location.Timestamp;
                measurements.Add("GPS", string.Create(CultureInfo.InvariantCulture,
                    $"{accuracyName}: fix in {fix.Elapsed.TotalSeconds:0.0} s, accuracy {Format(fix.AccuracyMetres)}, reading {Math.Max(0, age.TotalSeconds):0} s old"));
                return fix;
            }

            measurements.Add("GPS", string.Create(CultureInfo.InvariantCulture,
                $"{accuracyName}: no fix after {stopwatch.Elapsed.TotalSeconds:0.0} s (timeout {timeout.TotalSeconds:0} s)"));
            LastProblem = $"No location within {timeout.TotalSeconds:0} seconds. Move near a window or outdoors and try again.";
        }
        catch (FeatureNotEnabledException)
        {
            LastProblem = "Location is turned off on this device. Turn it on and try again.";
        }
        catch (FeatureNotSupportedException)
        {
            LastProblem = "Location is not available on this device.";
        }
        catch (PermissionException)
        {
            LastProblem = "Location permission was not granted.";
        }
        catch (OperationCanceledException)
        {
            LastProblem = "The location request was cancelled.";
            return null;
        }
        catch (Exception exception)
        {
            LastProblem = $"Location is not available: {exception.Message}";
        }

        return settings.UseLastKnownLocation ? await TryLastKnownAsync(accuracyName) : null;
    }

    private async Task<LocationFix?> TryLastKnownAsync(string accuracyName)
    {
        try
        {
            var stopwatch = Stopwatch.StartNew();
            var last = await Geolocation.Default.GetLastKnownLocationAsync();
            if (last is null)
            {
                return null;
            }

            var fix = ToFix(last, stopwatch.Elapsed, accuracyName, isLastKnown: true);
            measurements.Add("GPS", string.Create(CultureInfo.InvariantCulture,
                $"last known location used, {(DateTime.Now - fix.TakenAtLocal).TotalMinutes:0} min old, accuracy {Format(fix.AccuracyMetres)}"));
            LastProblem = null;
            return fix;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static LocationFix ToFix(Location location, TimeSpan elapsed, string accuracyName, bool isLastKnown) => new()
    {
        Point = new GeoPoint(location.Latitude, location.Longitude),
        AccuracyMetres = location.Accuracy,
        TakenAtLocal = location.Timestamp.LocalDateTime,
        Elapsed = elapsed,
        AccuracySetting = accuracyName,
        IsLastKnown = isLastKnown
    };

    private static string Format(double? metres) =>
        metres is { } value ? string.Create(CultureInfo.InvariantCulture, $"{value:0} m") : "not reported";
}
