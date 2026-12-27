using System.Diagnostics;
using System.Globalization;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// One scanner page for three jobs, chosen by scanner?purpose=...
/// - find (UC1): known shipment → "../shipment-details?trackingNumber=..." replaces the scanner; unknown → offer
///   "Create shipment" (../shipment-edit?newTrackingNumber=...).
/// - intake (UC2): returns the value to the intake page with GoToAsync("..", parameters).
/// - bag (UC3): continuous; each value goes into the open bag (BagService) with a live count; "Done" returns.
/// The camera is Android only; on Windows (and as a fallback anywhere) the tracking number is typed by hand.
/// The page code-behind owns the camera view and hands every decoded value to <see cref="ProcessCommand"/>.
/// </summary>
public sealed partial class ScannerViewModel(AppServices services) : ViewModelBase(services), IQueryAttributable
{
    private static readonly TimeSpan RepeatWindow = TimeSpan.FromSeconds(2.5);

    private readonly Stopwatch decodeTimer = new();
    private string? lastValue;
    private DateTime lastValueAt;

    /// <summary>The camera view is created only on Android, where ZXing can use the camera.</summary>
    public static bool IsCameraPlatform => DeviceInfo.Current.Platform == DevicePlatform.Android;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBagMode), nameof(IsFindMode), nameof(Title), nameof(Instructions))]
    public partial string Purpose { get; private set; } = ScanPurpose.Find;

    public bool IsBagMode => Purpose == ScanPurpose.Bag;

    public bool IsFindMode => Purpose == ScanPurpose.Find;

    public string Title => Purpose switch
    {
        ScanPurpose.Bag => "Scan into bag",
        ScanPurpose.Intake => "Scan parcel label",
        _ => "Scan to find"
    };

    public string Instructions => Purpose switch
    {
        ScanPurpose.Bag => "Scan each parcel. Duplicates and unknown parcels are rejected.",
        ScanPurpose.Intake => "Scan the label on the parcel to confirm it.",
        _ => "Point the camera at a QR code or barcode."
    };

    /// <summary>True once the camera permission is granted on a device that has a camera (the view then starts it).</summary>
    [ObservableProperty]
    public partial bool IsCameraReady { get; private set; }

    [ObservableProperty]
    public partial bool IsTorchOn { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = "Starting…";

    [ObservableProperty]
    public partial string? FallbackMessage { get; private set; }

    /// <summary>Last decoded value, format and decode time (shown for any code, even if it is not a tracking number).</summary>
    [ObservableProperty]
    public partial string? LastDecoded { get; private set; }

    [ObservableProperty]
    public partial string? DecodeTimeText { get; private set; }

    /// <summary>Manual entry fallback (TrackingNumberBehavior keeps it in the APX-######## shape).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitManualCommand))]
    public partial string ManualText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitManualCommand))]
    public partial bool IsManualValid { get; set; }

    /// <summary>UC1: the scanned number is not a shipment yet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotFound))]
    public partial string? NotFoundTrackingNumber { get; private set; }

    public bool HasNotFound => NotFoundTrackingNumber is not null;

    // Feedback flash (Part F): bound by DataTriggers on the scan frame.
    [ObservableProperty]
    public partial bool IsAcceptedFlash { get; private set; }

    [ObservableProperty]
    public partial bool IsRejectedFlash { get; private set; }

    // Bag mode counter.
    [ObservableProperty]
    public partial int BagCount { get; private set; }

    [ObservableProperty]
    public partial int BagLimit { get; private set; }

    [ObservableProperty]
    public partial double BagFill { get; private set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        var purpose = Routes.ReadString(query, Routes.Query.Purpose);
        Purpose = purpose is ScanPurpose.Bag or ScanPurpose.Intake ? purpose : ScanPurpose.Find;
        UpdateBagCounter();
    }

    /// <summary>Page Appearing: ask for the camera now (the moment it is needed), or explain the fallback.</summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task AppearingAsync()
    {
        UpdateBagCounter();
        if (IsCameraReady)
        {
            return;
        }

        if (!IsCameraPlatform)
        {
            FallbackMessage = "Camera scanning is not available on Windows. Type the tracking number below.";
            StatusText = "Manual entry";
            return;
        }

        if (!ApplyPermission(await Services.PermissionGate.RequestCameraAsync(), "The camera"))
        {
            FallbackMessage = "Without the camera you can still type the tracking number below.";
            StatusText = "Camera not allowed";
            return;
        }

        FallbackMessage = null;
        IsCameraReady = true;
        RestartTimer();
    }

    [RelayCommand]
    private void ToggleTorch() => IsTorchOn = !IsTorchOn;

    /// <summary>Starts a new decode measurement (D1: three attempts on the same label).</summary>
    [RelayCommand]
    private void ScanAgain()
    {
        NotFoundTrackingNumber = null;
        lastValue = null;
        RestartTimer();
    }

    private bool CanSubmitManual() => IsManualValid || TrackingNumbers.IsValid(ManualText);

    [RelayCommand(CanExecute = nameof(CanSubmitManual))]
    private async Task SubmitManualAsync()
    {
        var value = ManualText;
        ManualText = string.Empty;
        await HandleAsync(new ScanInput(value, "Manual", FromCamera: false));
    }

    /// <summary>Called by the page for every decoded value; repeats of the same value within 2.5 s are ignored.</summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task ProcessAsync(ScanInput? input)
    {
        if (input is null || string.IsNullOrWhiteSpace(input.Value))
        {
            return;
        }

        if (input.Value == lastValue && DateTime.Now - lastValueAt < RepeatWindow)
        {
            return;
        }

        lastValue = input.Value;
        lastValueAt = DateTime.Now;
        await HandleAsync(input);
    }

    private async Task HandleAsync(ScanInput input)
    {
        if (input.FromCamera)
        {
            var elapsed = decodeTimer.Elapsed;
            if (decodeTimer.IsRunning)
            {
                decodeTimer.Stop();
                DecodeTimeText = string.Create(CultureInfo.CurrentCulture, $"Decoded in {elapsed.TotalSeconds:0.00} s ({input.Format})");
                Services.Measurements.Add("Decode", string.Create(CultureInfo.InvariantCulture,
                    $"{input.Format} '{input.Value}' in {elapsed.TotalSeconds:0.00} s"));
            }
        }

        LastDecoded = input.FromCamera ? $"{input.Value}  ·  {input.Format}" : input.Value;

        switch (Purpose)
        {
            case ScanPurpose.Bag:
                await AddToBagAsync(input.Value);
                // Time the next parcel, but keep the added / duplicate / unknown message on screen.
                decodeTimer.Restart();
                break;
            case ScanPurpose.Intake:
                Accept("Label read");
                await GoToAsync("..", new ShellNavigationQueryParameters { [Routes.Query.Scanned] = input.Value });
                break;
            default:
                await FindAsync(input.Value);
                break;
        }
    }

    private async Task FindAsync(string value)
    {
        NotFoundTrackingNumber = null;
        var trackingNumber = TrackingNumbers.Normalize(value);
        if (trackingNumber is null)
        {
            Reject("Not an ApexPost tracking number");
            return;
        }

        Shipment? found = null;
        var ok = await RunAsync(async () => found = await Data.GetShipmentAsync(trackingNumber), error =>
        {
            if (error.Kind == DataErrorKind.NotFound)
            {
                ErrorMessage = null; // shown as the "Create shipment" offer instead
                NotFoundTrackingNumber = trackingNumber;
            }
        });

        if (ok && found is not null)
        {
            Accept($"Found {trackingNumber}");
            // "../route": the details page replaces the scanner, so Back returns to where the scan started.
            await GoToAsync($"../{Routes.ShipmentDetails}?{Routes.Query.TrackingNumber}={Routes.Encode(trackingNumber)}");
        }
        else if (NotFoundTrackingNumber is not null)
        {
            Reject($"{trackingNumber} not found");
        }
        else
        {
            Reject("Could not check the shipment");
        }
    }

    [RelayCommand]
    private Task CreateShipmentAsync() =>
        NotFoundTrackingNumber is { } trackingNumber
            ? GoToAsync($"../{Routes.ShipmentEdit}?{Routes.Query.NewTrackingNumber}={Routes.Encode(trackingNumber)}")
            : Task.CompletedTask;

    private async Task AddToBagAsync(string value)
    {
        BagAddResult result;
        try
        {
            result = await Services.Bags.TryAddAsync(value);
        }
        catch (DataServiceException exception) when (exception.Kind == DataErrorKind.SessionExpired)
        {
            Services.Session.End(DataServiceException.Messages.SessionExpired);
            return;
        }

        UpdateBagCounter();
        if (result.IsAdded)
        {
            Accept(result.Message);
        }
        else
        {
            Reject(result.Message);
        }
    }

    /// <summary>Bag mode: back to the bag page, telling it how many parcels the bag now holds.</summary>
    [RelayCommand]
    private Task DoneAsync() =>
        GoToAsync("..", new ShellNavigationQueryParameters { [Routes.Query.ScannedCount] = Services.Bags.Count });

    private void Accept(string message)
    {
        StatusText = message;
        Services.Feedback.Accepted();
        _ = FlashAsync(accepted: true);
    }

    private void Reject(string message)
    {
        StatusText = message;
        Services.Feedback.Rejected();
        _ = FlashAsync(accepted: false);
    }

    private async Task FlashAsync(bool accepted)
    {
        IsAcceptedFlash = accepted;
        IsRejectedFlash = !accepted;
        await Task.Delay(900);
        IsAcceptedFlash = false;
        IsRejectedFlash = false;
    }

    private void RestartTimer()
    {
        decodeTimer.Restart();
        if (IsCameraReady)
        {
            StatusText = Instructions;
        }
    }

    private void UpdateBagCounter()
    {
        BagCount = Services.Bags.Count;
        BagLimit = Services.Bags.Limit;
        BagFill = BagLimit == 0 ? 0 : (double)BagCount / BagLimit;
    }
}
