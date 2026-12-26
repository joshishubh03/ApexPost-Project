namespace ApexPost.Branch.Services;

/// <summary>
/// The objects every ViewModel needs, created once in <see cref="App"/> and passed through constructors
/// (no DI container). Week 9 adds the device feature services.
/// </summary>
public sealed class AppServices
{
    public AppServices(IShipmentDataService data, AppSession session, ThemeManager themes)
    {
        Data = data;
        Session = session;
        Themes = themes;
        Settings = new AppSettings();
        Measurements = new MeasurementLog();
        PermissionGate = new PermissionGate();
        Location = new LocationService(Settings, Measurements);
        Photos = new PhotoService(Settings, Measurements);
        Intake = new IntakeStore();
        Bags = new BagService(data, Settings);
        Branches = new BranchDirectory();
        Barcodes = new BarcodeImageService();
        Feedback = new ScanFeedbackService();
    }

    public IShipmentDataService Data { get; }

    public AppSession Session { get; }

    public ThemeManager Themes { get; }

    public AppSettings Settings { get; }

    public MeasurementLog Measurements { get; }

    public PermissionGate PermissionGate { get; }

    public LocationService Location { get; }

    public PhotoService Photos { get; }

    public IntakeStore Intake { get; }

    public BagService Bags { get; }

    public BranchDirectory Branches { get; }

    public BarcodeImageService Barcodes { get; }

    public ScanFeedbackService Feedback { get; }
}
