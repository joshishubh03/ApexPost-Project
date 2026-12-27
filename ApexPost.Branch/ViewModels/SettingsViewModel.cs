using System.Collections.ObjectModel;
using System.Text;
using ApexPost.Branch.Config;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Theme (Light / Dark / System, remembered), the device feature settings behind decisions D2, D3, D5 and D7 (all
/// two-way bound and saved in Preferences), the measurements list, the API address and Sign out.
/// </summary>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly AppSettings settings;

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
    }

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
