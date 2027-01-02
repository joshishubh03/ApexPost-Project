using Android.App;
using Android.Content;
using AndroidX.Core.App;
using Plugin.Firebase.CloudMessaging;
using Plugin.Firebase.CloudMessaging.Platforms.Android.Extensions;

namespace ApexPost.Branch.Push;

/// <summary>
/// Android half of <see cref="PushService"/>, on Plugin.Firebase.CloudMessaging 4.0.1 (Core 4.2.0).
/// CrossFirebase.Initialize runs once in the Android OnCreate lifecycle hook in MauiProgram; MainActivity passes every
/// intent to FirebaseCloudMessagingImplementation.OnNewIntent so a tapped notification raises NotificationTapped
/// (FCM Notification Panel Guide).
/// </summary>
public sealed partial class PushService
{
    private static int nextNotificationId = 2000;
    private bool eventsAttached;

    private partial bool PlatformIsSupported => CrossFirebaseCloudMessaging.IsSupported;

    /// <summary>PN2: both channels exist before the first message (Android 8+ shows nothing without a channel).</summary>
    private partial void PlatformCreateChannels()
    {
        FirebaseCloudMessagingImplementation.ChannelId = ShipmentChannelId;
        FirebaseCloudMessagingImplementation.SmallIconRef = Resource.Drawable.ic_notification;
        // Foreground messages become the in-app banner (PN4) instead of a second notification in the shade;
        // data-only messages that arrive in the background still get a notification.
        FirebaseCloudMessagingImplementation.ShowLocalNotificationAction = ShowLocalNotification;

        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            return;
        }

        if (Platform.AppContext.GetSystemService(Context.NotificationService) is NotificationManager manager)
        {
            manager.CreateNotificationChannel(new NotificationChannel(ShipmentChannelId, "Shipment updates", NotificationImportance.High)
            {
                Description = "Changes to shipments at your counter"
            });
            manager.CreateNotificationChannel(new NotificationChannel(AnnouncementChannelId, "Branch announcements", NotificationImportance.Default)
            {
                Description = "Messages for everyone at your branch"
            });
        }
    }

    private partial void PlatformAttachEvents()
    {
        if (eventsAttached)
        {
            return;
        }

        eventsAttached = true;
        var messaging = CrossFirebaseCloudMessaging.Current;
        messaging.TokenChanged += (_, e) => OnTokenChanged(e.Token);
        messaging.NotificationReceived += (_, e) => OnMessageReceived(e.Notification.Title, e.Notification.Body, e.Notification.Data);
        messaging.NotificationTapped += (_, e) => OnNotificationTapped(e.Notification.Title, e.Notification.Body, e.Notification.Data);
        messaging.Error += (_, e) => SetError(e.Message);
    }

    private partial Task PlatformCheckIfValidAsync() => CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();

    private partial async Task<string?> PlatformGetTokenAsync() => await CrossFirebaseCloudMessaging.Current.GetTokenAsync();

    private partial Task PlatformSubscribeAsync(string topic) => CrossFirebaseCloudMessaging.Current.SubscribeToTopicAsync(topic);

    private partial Task PlatformUnsubscribeAsync(string topic) => CrossFirebaseCloudMessaging.Current.UnsubscribeFromTopicAsync(topic);

    private void ShowLocalNotification(FCMNotification message)
    {
        if (notifications.IsForeground)
        {
            return; // the banner is shown instead (PN4)
        }

        var context = Platform.AppContext;
        if (context.PackageManager?.GetLaunchIntentForPackage(context.PackageName!) is not { } intent)
        {
            return;
        }

        intent.PutExtra(FirebaseCloudMessagingImplementation.IntentKeyFCMNotification, message.ToBundle());
        intent.SetFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop);
        var id = Interlocked.Increment(ref nextNotificationId);
        var pending = PendingIntent.GetActivity(context, id, intent, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
        var channel = message.Data is not null && message.Data.ContainsKey(TrackingNumberKey) ? ShipmentChannelId : AnnouncementChannelId;
        var builder = new NotificationCompat.Builder(context, channel);
        builder.SetSmallIcon(Resource.Drawable.ic_notification);
        builder.SetContentTitle(message.Title ?? "ApexPost");
        builder.SetContentText(message.Body ?? string.Empty);
        builder.SetAutoCancel(true);
        builder.SetContentIntent(pending);
        if (builder.Build() is { } notification)
        {
            NotificationManagerCompat.From(context)?.Notify(id, notification);
        }
    }
}
