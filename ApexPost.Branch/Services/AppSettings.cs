namespace ApexPost.Branch.Services;

/// <summary>
/// The user's choices for the device features, remembered with Preferences. The defaults are starting values; the
/// branch team picks the final ones from their own measurements (DECISIONS.md, D2, D3, D5 and D7) and can change them
/// in Settings without a new build.
/// </summary>
public sealed class AppSettings
{
    public const string AccuracyMedium = "Medium";
    public const string AccuracyHigh = "High";

    public static IReadOnlyList<string> AccuracyChoices { get; } = [AccuracyMedium, AccuracyHigh];

    /// <summary>Photo sizes offered in Settings: 0 means the camera's full size.</summary>
    public static IReadOnlyList<int> PhotoWidthChoices { get; } = [0, 1600, 1024, 640];

    private static IPreferences Store => Preferences.Default;

    /// <summary>D7: how many parcels fit in one dispatch bag.</summary>
    public int BagLimit
    {
        get => Store.Get("bag_limit", 20);
        set => Store.Set("bag_limit", Math.Clamp(value, 1, 200));
    }

    /// <summary>D3: GPS accuracy, "Medium" or "High".</summary>
    public string GpsAccuracy
    {
        get => Store.Get("gps_accuracy", AccuracyHigh);
        set => Store.Set("gps_accuracy", AccuracyChoices.Contains(value) ? value : AccuracyHigh);
    }

    /// <summary>D3: how long to wait for a fix.</summary>
    public int GpsTimeoutSeconds
    {
        get => Store.Get("gps_timeout_seconds", 10);
        set => Store.Set("gps_timeout_seconds", Math.Clamp(value, 2, 60));
    }

    /// <summary>D3: fall back to the last known location when no new fix arrives in time.</summary>
    public bool UseLastKnownLocation
    {
        get => Store.Get("gps_use_last_known", false);
        set => Store.Set("gps_use_last_known", value);
    }

    /// <summary>D2: maximum photo width in pixels; 0 keeps the camera's full size.</summary>
    public int PhotoMaxWidth
    {
        get => Store.Get("photo_max_width", 1600);
        set => Store.Set("photo_max_width", PhotoWidthChoices.Contains(value) ? value : 1600);
    }

    /// <summary>D2: JPEG quality, 30-89 (MAUI 10 saves PNG at 90 and above when the size is not limited).</summary>
    public int PhotoQuality
    {
        get => Store.Get("photo_quality", 80);
        set => Store.Set("photo_quality", Math.Clamp(value, 30, 89));
    }

    /// <summary>D2: intake photos older than this are deleted when the app starts.</summary>
    public int KeepPhotosDays
    {
        get => Store.Get("photo_keep_days", 30);
        set => Store.Set("photo_keep_days", Math.Clamp(value, 1, 365));
    }

    /// <summary>D5: the largest CSV file accepted, in data rows.</summary>
    public int CsvMaxRows
    {
        get => Store.Get("csv_max_rows", 200);
        set => Store.Set("csv_max_rows", Math.Clamp(value, 10, 1000));
    }

    /// <summary>D5: stop the import at the first row the API rejects, instead of continuing with the rest.</summary>
    public bool CsvStopOnFirstError
    {
        get => Store.Get("csv_stop_on_first_error", false);
        set => Store.Set("csv_stop_on_first_error", value);
    }

    /// <summary>Week 10 (PN1): this counter's branch code; the Firebase topic is branch-&lt;code&gt;.</summary>
    public string BranchCode
    {
        get => Store.Get("branch_code", "PNQ-01");
        set => Store.Set("branch_code", string.IsNullOrWhiteSpace(value) ? "PNQ-01" : value.Trim().ToUpperInvariant());
    }

    /// <summary>Week 10 (PN2): push alerts turned on in Settings (the permission is asked for at that moment).</summary>
    public bool AlertsEnabled
    {
        get => Store.Get("alerts_enabled", false);
        set => Store.Set("alerts_enabled", value);
    }

    /// <summary>Week 10 (PN1): subscribed to the branch topic.</summary>
    public bool BranchTopicEnabled
    {
        get => Store.Get("branch_topic_enabled", true);
        set => Store.Set("branch_topic_enabled", value);
    }

    /// <summary>Week 10 (PN1): the topic Firebase has this phone subscribed to, or null.</summary>
    public string? SubscribedTopic
    {
        get => Store.Get("subscribed_topic", string.Empty) is { Length: > 0 } topic ? topic : null;
        set => Store.Set("subscribed_topic", value ?? string.Empty);
    }

    /// <summary>Week 10 (D3): cached shipments not refreshed for this many days are removed at start-up.</summary>
    public int KeepCacheDays
    {
        get => Store.Get("cache_keep_days", 7);
        set => Store.Set("cache_keep_days", Math.Clamp(value, 1, 30));
    }
}
