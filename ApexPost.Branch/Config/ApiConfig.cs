namespace ApexPost.Branch.Config;

/// <summary>
/// The one place that knows the API address. Multi-target platform abstraction: the same code compiles for Android
/// and Windows, and #if picks the address each platform can reach.
/// </summary>
public static class ApiConfig
{
#if ANDROID
    // Android uses the second, http-only API instance on port 5302 (see README), because a phone or emulator does
    // not trust the PC's development certificate. Only these hosts may use cleartext
    // (Platforms/Android/Resources/xml/network_security_config.xml):
    //  - the emulator reaches the PC's localhost through 10.0.2.2;
    //  - a real phone on USB (or wireless debugging) reaches it through "adb reverse tcp:5302 tcp:5302",
    //    which makes the PC's port 5302 appear as 127.0.0.1:5302 on the phone.
    public static Uri BaseAddress { get; } = DeviceInfo.Current.DeviceType == DeviceType.Virtual
        ? new Uri("http://10.0.2.2:5302/")
        : new Uri("http://127.0.0.1:5302/");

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
