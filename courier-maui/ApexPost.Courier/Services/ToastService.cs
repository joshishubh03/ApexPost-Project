using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;

namespace ApexPost.Courier.Services;

/// <summary>
/// Legacy: Android.Widget.Toast in the Android project, found through [assembly: Dependency]. Now the
/// CommunityToolkit.Maui toast, which has an Android and a Windows implementation. The platform part
/// (<see cref="Duration"/>) is a partial member in Platforms/Android and Platforms/Windows.
/// </summary>
public sealed partial class ToastService : IToastService
{
    public void Show(string message) =>
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                await Toast.Make(message, Duration, 14).Show();
            }
            catch (Exception)
            {
                // A toast is a courtesy message; never let it stop the app.
            }
        });

    /// <summary>How long the message stays: short on a phone, longer on a desktop notification.</summary>
    private static partial ToastDuration Duration { get; }
}
