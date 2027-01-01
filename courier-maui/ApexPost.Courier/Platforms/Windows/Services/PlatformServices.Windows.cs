using CommunityToolkit.Maui.Core;

namespace ApexPost.Courier.Services;

// Windows halves of the platform services (Week 10 F-2). Compiled only for net10.0-windows.

public sealed partial class ToastService
{
    // A desktop notification is easy to miss; keep it a little longer.
    private static partial ToastDuration Duration => ToastDuration.Long;
}

public sealed partial class DeviceInfoService
{
    private static partial string PlatformName => "Windows";
}

public sealed partial class FileShareService
{
    // On Windows the share target reads the file after RequestAsync returns, so use a folder that is not cleaned up
    // while the app runs.
    private static partial string ShareFolder => FileSystem.AppDataDirectory;
}
