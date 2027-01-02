using System.Collections.ObjectModel;
using System.Text;
using ApexPost.Branch.Config;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Theme (Light / Dark / System, remembered), the device feature settings behind decisions D2, D3, D5 and D7 (all
/// two-way bound and saved in Preferences), the measurements list, the API address and Sign out.
/// Week 10: Firebase alerts (PN1/PN2: token tail, Copy token, topic switch; on Windows a note that Firebase is
/// Android only), the device id's last 6 characters (SC3), the outbox and the offline cache.
/// </summary>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly AppSettings settings;
    private bool applyingAlerts;
    private IDisposable? outboxListener;

    public SettingsViewModel(AppServices services)
        : base(services)
    {
        settings = services.Settings;
        Themes = new ObservableCollection<string>(ThemeManager.Choices);
        AccuracyChoices = new ObservableCollection<string>(AppSettings.AccuracyChoices);
        PhotoSizeChoices = new ObservableCollection<string>(
            AppSettings.PhotoWidthChoices.Select(width => width == 0 ? "Full size (camera)" : $"Max {width} px"));

        SelectedTheme = services.Themes.Current;
        BagLimit = settings.BagLimit;
        GpsAccuracy = settings.GpsAccuracy;
        GpsTimeoutSeconds = settings.GpsTimeoutSeconds;
        UseLastKnownLocation = settings.UseLastKnownLocation;
        PhotoSizeIndex = Math.Max(0, AppSettings.PhotoWidthChoices.ToList().IndexOf(settings.PhotoMaxWidth));
        PhotoQuality = settings.PhotoQuality;
        KeepPhotosDays = settings.KeepPhotosDays;
        CsvMaxRows = settings.CsvMaxRows;
        CsvStopOnFirstError = settings.CsvStopOnFirstError;
        _ = services.Measurements.LoadAsync();

        AlertsEnabled = settings.AlertsEnabled;
        TopicEnabled = settings.BranchTopicEnabled;
        BranchCode = settings.BranchCode;
        KeepCacheDays = settings.KeepCacheDays;
    }

    // ---- Week 10 -----------------------------------------------------------------------------------------------

    public bool PushSupported => Services.Push.IsSupported;

    public bool PushNotSupported => !Services.Push.IsSupported;

    public string FirebaseNote => Services.Push.UnsupportedReason;

    public string TokenText => $"FCM token: {Services.Push.TokenTail}";

    public string TopicText => $"{Services.Push.TopicText} (topic {Services.Push.Topic})";

    [ObservableProperty]
    public partial string DeviceIdText { get; private set; } = "Device id: …";

    [ObservableProperty]
    public partial string WaitingText { get; private set; } = string.Empty;

    public string CacheText => $"{Services.Offline.CachedCount} shipments saved on this phone" +
                               (Services.Offline.LastUpdated is { } updated ? $", last updated {updated.LocalDateTime:dd MMM HH:mm}" : string.Empty);

    public string SecureStorageText => Services.Tokens.LastProblem ??
                                       "Your sign-in is kept in the system's secure storage (Android Keystore / Windows DPAPI), never in the local database.";

    /// <summary>PN2: turning this on asks for the notification permission (Android 13+), not at launch.</summary>
    [ObservableProperty]
    public partial bool AlertsEnabled { get; set; }

    partial void OnAlertsEnabledChanged(bool value)
    {
        if (!applyingAlerts)
        {
            _ = ApplyAlertsAsync(value);
        }
    }

    [ObservableProperty]
    public partial bool TopicEnabled { get; set; }

    partial void OnTopicEnabledChanged(bool value) => _ = Services.Push.SetTopicEnabledAsync(value);

    [ObservableProperty]
    public partial string BranchCode { get; set; } = string.Empty;

    partial void OnBranchCodeChanged(string value)
    {
        settings.BranchCode = value;
        OnPropertyChanged(nameof(TopicText));
    }

    [ObservableProperty]
    public partial int KeepCacheDays { get; set; }

    partial void OnKeepCacheDaysChanged(int value) => settings.KeepCacheDays = value;

    /// <summary>Page Appearing: listen to Firebase and outbox changes while the page is on screen.</summary>
    public void Start()
    {
        Services.Push.StateChanged += OnPushChanged;
        outboxListener ??= Services.Outbox.Listen(UpdateWaiting);
        UpdateWaiting();
        OnPushChanged(this, EventArgs.Empty);
        OnPropertyChanged(nameof(CacheText));
        _ = LoadDeviceIdAsync();
    }

    public void Stop()
    {
        Services.Push.StateChanged -= OnPushChanged;
        outboxListener?.Dispose();
        outboxListener = null;
        _ = Services.Push.ApplyBranchCodeAsync();
    }

    [RelayCommand]
    private async Task CopyTokenAsync()
    {
        InfoMessage = await Services.Push.CopyTokenAsync()
            ? "Token copied. Paste it into Firebase Console > Messaging > Send test message."
            : "There is no token yet. Turn alerts on first.";
    }

    [RelayCommand]
    private Task RefreshTokenAsync() => Services.Push.RefreshTokenAsync();

    [RelayCommand]
    private Task OpenOutboxAsync() => GoToAsync(Routes.Outbox);

    [RelayCommand]
    private Task OpenNotificationsAsync() => GoToAsync(Routes.Notifications);

    private async Task ApplyAlertsAsync(bool turnOn)
    {
        if (!turnOn)
        {
            await Services.Push.DisableAlertsAsync();
            PermissionMessage = null;
            return;
        }

        var outcome = await Services.Push.EnableAlertsAsync(Services.PermissionGate);
        if (!ApplyPermission(outcome, "Notifications"))
        {
            // PN2: after a refusal the switch goes back off and the message explains why, with "Open settings".
            applyingAlerts = true;
            AlertsEnabled = false;
            applyingAlerts = false;
            PermissionMessage = outcome == PermissionOutcome.DeniedPermanently
                ? "Notifications are turned off for ApexPost Branch and Android won't ask again. Open settings > Notifications to allow them, or use the Notifications page in the app."
                : "Without this permission, messages about shipments can't appear in the notification shade. The Notifications page in the app still lists them.";
        }
    }

    private void OnPushChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(TokenText));
        OnPropertyChanged(nameof(TopicText));
    }

    private void UpdateWaiting()
    {
        var waiting = Services.Outbox.WaitingCount;
        var attention = Services.Outbox.NeedsAttentionCount;
        WaitingText = attention > 0 ? $"Waiting to send ({waiting}) · {attention} need attention" : $"Waiting to send ({waiting})";
    }

    private async Task LoadDeviceIdAsync() => DeviceIdText = $"Device id: {await Services.DeviceId.GetShortAsync()}";

    public ObservableCollection<string> Themes { get; }

    public ObservableCollection<string> AccuracyChoices { get; }

    public ObservableCollection<string> PhotoSizeChoices { get; }

    public ObservableCollection<MeasurementEntry> Measurements => Services.Measurements.Entries;

    [ObservableProperty]
    public partial string SelectedTheme { get; set; } = ThemeManager.System;

    partial void OnSelectedThemeChanged(string value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            Services.Themes.Apply(value);
        }
    }

    [ObservableProperty]
    public partial int BagLimit { get; set; }

    partial void OnBagLimitChanged(int value) => settings.BagLimit = value;

    [ObservableProperty]
    public partial string GpsAccuracy { get; set; } = AppSettings.AccuracyHigh;

    partial void OnGpsAccuracyChanged(string value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            settings.GpsAccuracy = value;
        }
    }

    [ObservableProperty]
    public partial int GpsTimeoutSeconds { get; set; }

    partial void OnGpsTimeoutSecondsChanged(int value) => settings.GpsTimeoutSeconds = value;

    [ObservableProperty]
    public partial bool UseLastKnownLocation { get; set; }

    partial void OnUseLastKnownLocationChanged(bool value) => settings.UseLastKnownLocation = value;

    [ObservableProperty]
    public partial int PhotoSizeIndex { get; set; }

    partial void OnPhotoSizeIndexChanged(int value)
    {
        if (value >= 0 && value < AppSettings.PhotoWidthChoices.Count)
        {
            settings.PhotoMaxWidth = AppSettings.PhotoWidthChoices[value];
        }
    }

    [ObservableProperty]
    public partial int PhotoQuality { get; set; }

    partial void OnPhotoQualityChanged(int value) => settings.PhotoQuality = value;

    [ObservableProperty]
    public partial int KeepPhotosDays { get; set; }

    partial void OnKeepPhotosDaysChanged(int value) => settings.KeepPhotosDays = value;

    [ObservableProperty]
    public partial int CsvMaxRows { get; set; }

    partial void OnCsvMaxRowsChanged(int value) => settings.CsvMaxRows = value;

    [ObservableProperty]
    public partial bool CsvStopOnFirstError { get; set; }

    partial void OnCsvStopOnFirstErrorChanged(bool value) => settings.CsvStopOnFirstError = value;

    public string ApiAddress => ApiConfig.BaseAddress.ToString();

    public string SourceName => Data.SourceName;

    public string PlatformName => ApiConfig.PlatformName;

    public string UserName => Services.Session.User?.UserName ?? string.Empty;

    public string RolesText => Services.Session.User?.RolesText ?? string.Empty;

    public string ExpiresText => Services.Session.User is { } user
        ? $"Session valid until {user.ExpiresAtUtc.LocalDateTime:t}"
        : string.Empty;

#if DEBUG
    public bool ShowTestingTools => true;
#else
    public bool ShowTestingTools => false;
#endif

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInfo))]
    public partial string? InfoMessage { get; private set; }

    public bool HasInfo => !string.IsNullOrEmpty(InfoMessage);

    [RelayCommand]
    private void SignOut() => Services.Session.End("You have signed out.");

    [RelayCommand]
    private void InvalidateSession()
    {
        Data.InvalidateSessionForTesting();
        InfoMessage = "The token was replaced with an invalid one. The next request gets 401 and returns to sign-in.";
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task ExportMeasurementsAsync(CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Services.Measurements.ToCsv()));
        var result = await FileSaver.Default.SaveAsync($"apexpost-measurements-{DateTime.Now:yyyyMMdd-HHmm}.csv", stream, cancellationToken: cancellationToken);
        InfoMessage = result.IsSuccessful ? $"Saved to {result.FilePath}" : $"Not saved: {result.Exception?.Message ?? "cancelled"}";
    }

    [RelayCommand]
    private Task ClearMeasurementsAsync() => Services.Measurements.ClearAsync();
}
