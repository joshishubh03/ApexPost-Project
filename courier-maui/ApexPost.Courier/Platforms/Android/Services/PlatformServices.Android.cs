using CommunityToolkit.Maui.Core;

namespace ApexPost.Courier.Services;

// Android halves of the platform services (Week 10 F-2). Compiled only for net10.0-android because it is under
// Platforms/Android.

public sealed partial class ToastService
{
    private static partial ToastDuration Duration => ToastDuration.Short;
}

public sealed partial class DeviceInfoService
{
    private static partial string PlatformName => "Android";
}

public sealed partial class FileShareService
{
    // The cache folder is private to the app; the share sheet gets read access through the FileProvider .NET MAUI adds.
    private static partial string ShareFolder => FileSystem.CacheDirectory;
}
