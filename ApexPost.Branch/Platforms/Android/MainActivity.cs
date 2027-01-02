using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Plugin.Firebase.CloudMessaging;

namespace ApexPost.Branch;

/// <summary>
/// Week 10 (PN3): LaunchMode SingleTop so tapping a notification while the app runs delivers the intent to
/// OnNewIntent instead of starting a second activity. Both the launch intent (app was closed) and later intents
/// (app in the background) go to FirebaseCloudMessagingImplementation.OnNewIntent, which raises NotificationTapped
/// (FCM Notification Panel Guide); PushService then opens the shipment's details page.
/// </summary>
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // Android hands the old intent over again when the app is reopened from Recents or the activity is recreated;
        // that notification was already opened once.
        var fromRecents = Intent is not null && Intent.Flags.HasFlag(ActivityFlags.LaunchedFromHistory);
        if (savedInstanceState is null && !fromRecents)
        {
            HandleNotificationIntent(Intent);
        }
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleNotificationIntent(intent);
    }

    private static void HandleNotificationIntent(Intent? intent)
    {
        if (intent is null)
        {
            return;
        }

        try
        {
            FirebaseCloudMessagingImplementation.OnNewIntent(intent);
        }
        catch (Exception)
        {
            // Firebase not configured (no google-services.json): the app still opens normally.
        }
    }
}
