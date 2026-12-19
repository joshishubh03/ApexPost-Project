namespace ApexPost.Branch.Config;

/// <summary>
/// The one place that knows the API address. Multi-target platform abstraction: the same code compiles for Android
/// and Windows, and #if picks the address each platform can reach.
/// </summary>
public static class ApiConfig
{
#if ANDROID
    // The Android emulator reaches the PC's localhost through 10.0.2.2. It does not trust the PC's development
    // certificate, so in Development a second, http-only API instance runs on port 5302 (see README). Only this
    // host may use cleartext (Platforms/Android/Resources/xml/network_security_config.xml).
    public static Uri BaseAddress { get; } = new("http://10.0.2.2:5302/");

    public const string PlatformName = "Android";
#elif WINDOWS
    // Windows trusts the ASP.NET Core development certificate, so it uses the API's https launch profile.
    public static Uri BaseAddress { get; } = new("https://localhost:7301/");

    public const string PlatformName = "Windows";
#else
    public static Uri BaseAddress { get; } = new("https://localhost:7301/");

    public const string PlatformName = "Other";
#endif

    /// <summary>Request timeout, so an unreachable API turns into a clear message instead of a long wait.</summary>
    public static TimeSpan Timeout { get; } = TimeSpan.FromSeconds(15);
}
