namespace ApexPost.Courier.Services;

/// <summary>
/// Legacy: Android.OS.Build in the Android project. Now wraps .NET MAUI's <see cref="IDeviceInfo"/>; the platform name
/// comes from a partial member implemented in Platforms/Android and Platforms/Windows.
/// </summary>
public sealed partial class DeviceInfoService(IDeviceInfo deviceInfo) : IDeviceInfoService
{
    public string GetDeviceDescription() =>
        $"{deviceInfo.Manufacturer} {deviceInfo.Model} \u00b7 {PlatformName} {deviceInfo.VersionString}";

    private static partial string PlatformName { get; }
}
