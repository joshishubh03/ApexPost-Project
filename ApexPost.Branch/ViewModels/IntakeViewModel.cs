using System.Collections.ObjectModel;
using System.Globalization;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// UC2 counter intake, opened from details: intake?trackingNumber=... Photo (MediaPicker, saved under
/// AppDataDirectory, retake / remove), condition, notes, an optional label scan (scanner?purpose=intake returns the
/// value here), and "Mark received here" (GPS with a timeout). The record stays on the device (no API endpoint).
/// </summary>
public sealed partial class IntakeViewModel : ViewModelBase, IQueryAttributable
{
    public const int NotesMaxLength = 200;

    private bool saved;

    public IntakeViewModel(AppServices services)
        : base(services)
    {
        Conditions = new ObservableCollection<ParcelCondition>(Enum.GetValues<ParcelCondition>());
    }

    public ObservableCollection<ParcelCondition> Conditions { get; }

    [ObservableProperty]
    public partial string TrackingNumber { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial Shipment? Shipment { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPhoto), nameof(PhotoButtonText))]
    [NotifyCanExecuteChangedFor(nameof(RemovePhotoCommand))]
    public partial string? PhotoPath { get; private set; }

    public bool HasPhoto => !string.IsNullOrEmpty(PhotoPath);

    public string PhotoButtonText => HasPhoto ? "Retake photo" : (Services.Photos.IsCaptureSupported ? "Take photo" : "Choose photo file");

    [ObservableProperty]
    public partial long? PhotoBytes { get; private set; }

    [ObservableProperty]
    public partial string? PhotoInfo { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial ParcelCondition? SelectedCondition { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NotesCounterText))]
    public partial string Notes { get; set; } = string.Empty;

    public string NotesCounterText => $"{Notes.Length} / {NotesMaxLength}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocation))]
    public partial GeoPoint? Location { get; private set; }

    public bool HasLocation => Location is not null;

    [ObservableProperty]
    public partial double? AccuracyMetres { get; private set; }

    [ObservableProperty]
    public partial DateTime? LocationTime { get; private set; }

    [ObservableProperty]
    public partial string? LocationInfo { get; private set; }

    [ObservableProperty]
    public partial bool IsLocating { get; private set; }

    [ObservableProperty]
    public partial string? LabelCheckText { get; private set; }

    [ObservableProperty]
    public partial bool LabelMatches { get; private set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (Routes.ReadString(query, Routes.Query.TrackingNumber) is { } trackingNumber && TrackingNumber.Length == 0)
        {
            TrackingNumber = trackingNumber.ToUpperInvariant();
            LoadShipmentCommand.Execute(null);
        }

        // Result returned by the scanner: GoToAsync("..", { scanned = value }).
        if (Routes.ReadString(query, Routes.Query.Scanned) is { } scanned)
        {
            LabelMatches = string.Equals(scanned.Trim(), TrackingNumber, StringComparison.OrdinalIgnoreCase);
            LabelCheckText = LabelMatches
                ? $"Label matches {TrackingNumber}."
                : $"Scanned \"{scanned}\" – this is not {TrackingNumber}. Check the parcel.";
        }
    }

    [RelayCommand]
    private Task LoadShipmentAsync() => RunAsync(async () => Shipment = await Data.GetShipmentAsync(TrackingNumber));

    /// <summary>Shown next to the camera button only where a camera button exists; otherwise the main button already picks a file.</summary>
    public bool CanChooseFileSeparately => Services.Photos.IsCaptureSupported;

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task TakePhotoAsync()
    {
        // The camera permission is asked for here, the first time a photo is taken.
        if (Services.Photos.IsCaptureSupported &&
            !ApplyPermission(await Services.PermissionGate.RequestCameraAsync(), "Taking a parcel photo"))
        {
            return;
        }

        await SavePhotoAsync(fromFile: false);
    }

    /// <summary>
    /// Fallback for a PC without a webcam (and for a photo already on the device): pick an existing image file.
    /// No camera permission is needed for this.
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task ChoosePhotoFileAsync() => SavePhotoAsync(fromFile: true);

    private async Task SavePhotoAsync(bool fromFile)
    {
        try
        {
            var photo = await Services.Photos.TakeAsync(TrackingNumber, fromFile);
            if (photo is null)
            {
                return; // cancelled
            }

            PhotoService.Delete(PhotoPath); // retake: the old file is not kept
            PhotoPath = photo.Path;
            PhotoBytes = photo.Bytes;
            PhotoInfo = string.Create(CultureInfo.CurrentCulture, $"{photo.Bytes / 1024.0:0} KB · {photo.SettingText}");
        }
        catch (FeatureNotSupportedException)
        {
            ErrorMessage = "This device can't take or choose photos.";
        }
        catch (PermissionException)
        {
            ApplyPermission(PermissionOutcome.DeniedPermanently, "Taking a parcel photo");
        }
        catch (Exception exception)
        {
            ErrorMessage = $"The photo could not be saved: {exception.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(HasPhoto))]
    private void RemovePhoto()
    {
        PhotoService.Delete(PhotoPath);
        PhotoPath = null;
        PhotoBytes = null;
        PhotoInfo = null;
    }

    [RelayCommand]
    private Task ScanLabelAsync() => GoToAsync($"{Routes.Scanner}?{Routes.Query.Purpose}={ScanPurpose.Intake}");

    /// <summary>"Mark received here": the location permission is asked for now, then one GPS reading with a timeout.</summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task MarkReceivedHereAsync()
    {
        if (!ApplyPermission(await Services.PermissionGate.RequestLocationAsync(), "Marking where the parcel was received"))
        {
            return;
        }

        IsLocating = true;
        LocationInfo = $"Getting location ({Services.Settings.GpsAccuracy}, up to {Services.Settings.GpsTimeoutSeconds} s)…";
        try
        {
            var fix = await Services.Location.GetFixAsync();
            if (fix is null)
            {
                LocationInfo = Services.Location.LastProblem;
                return;
            }

            Location = fix.Point;
            AccuracyMetres = fix.AccuracyMetres;
            LocationTime = fix.TakenAtLocal;
            LocationInfo = fix.IsLastKnown
                ? "Last known location (no new fix in time)"
                : string.Create(CultureInfo.CurrentCulture, $"Fix in {fix.Elapsed.TotalSeconds:0.0} s · {fix.AccuracySetting} accuracy");
        }
        finally
        {
            IsLocating = false;
        }
    }

    private bool CanSave() => SelectedCondition is not null;

    [RelayCommand(CanExecute = nameof(CanSave), AllowConcurrentExecutions = false)]
    private async Task SaveAsync()
    {
        if (SelectedCondition is not { } condition)
        {
            return;
        }

        var notes = Notes.Trim();
        var record = new IntakeRecord
        {
            TrackingNumber = TrackingNumber,
            City = Shipment?.City ?? string.Empty,
            ReceivedAtLocal = DateTime.Now,
            Condition = condition,
            Notes = notes.Length == 0 ? null : notes,
            PhotoPath = PhotoPath,
            PhotoBytes = PhotoBytes,
            Latitude = Location?.Latitude,
            Longitude = Location?.Longitude,
            AccuracyMetres = AccuracyMetres,
            LocationTakenAtLocal = LocationTime,
            LabelScanned = LabelMatches
        };

        await Services.Intake.AddAsync(record);
        saved = true;
        await GoToAsync("..");
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (!saved)
        {
            RemovePhoto();
        }

        await GoToAsync("..");
    }
}
