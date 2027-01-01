namespace ApexPost.Branch.Services;

/// <summary>The four answers a screen has to handle when it asks for a permission.</summary>
public enum PermissionOutcome
{
    Granted,

    /// <summary>Refused once: asking again shows the system dialog again.</summary>
    Denied,

    /// <summary>Refused for good (or blocked by policy): only the system settings can change it now.</summary>
    DeniedPermanently,

    /// <summary>The device has no such feature.</summary>
    NotSupported
}

/// <summary>
/// Asks for camera and location permissions at the moment a feature needs them (never at start-up), and tells
/// "denied" apart from "denied permanently". On Android, after a refusal the system stops showing its dialog once
/// ShouldShowRationale turns false; from then on only "Open settings" helps.
/// </summary>
public sealed class PermissionGate
{
    public Task<PermissionOutcome> RequestCameraAsync() => RequestAsync<Permissions.Camera>();

    public Task<PermissionOutcome> RequestLocationAsync() => RequestAsync<Permissions.LocationWhenInUse>();

    /// <summary>Week 10 (PN2): POST_NOTIFICATIONS on Android 13+; older versions and Windows answer Granted.</summary>
    public Task<PermissionOutcome> RequestNotificationsAsync() => RequestAsync<Permissions.PostNotifications>();

    /// <summary>The message a screen shows for an outcome; null when the permission was granted.</summary>
    public static string? Explain(PermissionOutcome outcome, string feature) => outcome switch
    {
        PermissionOutcome.Granted => null,
        PermissionOutcome.Denied =>
            $"{feature} needs your permission. You said no, so this step can't be done. Tap the button again to be asked once more, or open settings to allow it.",
        PermissionOutcome.DeniedPermanently =>
            $"{feature} permission is turned off for ApexPost Branch, and the system won't ask again. Open settings > Permissions to allow it.",
        _ => $"{feature} is not available on this device."
    };

    private static async Task<PermissionOutcome> RequestAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        try
        {
            var status = await Permissions.CheckStatusAsync<TPermission>();
            if (status == PermissionStatus.Granted)
            {
                return PermissionOutcome.Granted;
            }

            if (status == PermissionStatus.Restricted)
            {
                return PermissionOutcome.DeniedPermanently;
            }

            status = await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<TPermission>);
            if (status == PermissionStatus.Granted)
            {
                return PermissionOutcome.Granted;
            }

            if (DeviceInfo.Current.Platform == DevicePlatform.Android)
            {
                // After a refusal Android lets the app ask again only while ShouldShowRationale is true.
                return Permissions.ShouldShowRationale<TPermission>() ? PermissionOutcome.Denied : PermissionOutcome.DeniedPermanently;
            }

            return PermissionOutcome.Denied;
        }
        catch (FeatureNotSupportedException)
        {
            return PermissionOutcome.NotSupported;
        }
        catch (PermissionException)
        {
            // The permission is missing from the manifest: a build mistake, but the app must not crash.
            return PermissionOutcome.NotSupported;
        }
    }
}
