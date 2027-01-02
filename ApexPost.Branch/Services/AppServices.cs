using ApexPost.Branch.Offline;
using ApexPost.Branch.Push;
using ApexPost.Branch.Security;

namespace ApexPost.Branch.Services;

/// <summary>
/// The objects every ViewModel needs, created once in <see cref="App"/> and passed through constructors
/// (no DI container in this app). Week 9 added the device feature services. Week 10 adds, in this order:
/// the Couchbase database (one instance for the app, OF1), its repositories, the outbox and its sender, the
/// offline-first data service that wraps the API service, the notification list, the connectivity monitor,
/// token storage and the device id (Part C) and Firebase messaging (Part A).
/// </summary>
public sealed class AppServices : IDisposable
{
    public AppServices(IShipmentDataService api, AppSession session, ThemeManager themes, TokenStorageService tokens)
    {
        Session = session;
        Themes = themes;
        Tokens = tokens;
        Settings = new AppSettings();
        Measurements = new MeasurementLog();
        PermissionGate = new PermissionGate();
        DeviceId = new DeviceIdentity();

        // Week 10 data layer: database -> repositories -> services -> ViewModels.
        Database = new CouchbaseDatabase();
        var shipmentCache = new CouchbaseShipmentCacheRepository(Database);
        var meta = new CouchbaseMetaRepository(Database);
        Notifications = new NotificationCenter(new CouchbaseNotificationRepository(Database));
        Network = new ConnectivityMonitor(Connectivity.Current, Notifications);
        Outbox = new OutboxService(new CouchbaseOutboxRepository(Database));
        Offline = new OfflineShipmentDataService(api, shipmentCache, meta, Outbox, () => Network.IsOnline);
        Data = Offline;
        var transport = api as IOutboxTransport
                        ?? throw new InvalidOperationException("The data service must be able to send outbox entries.");
        Sender = new OutboxSender(Outbox, shipmentCache, transport, DeviceId, Notifications, () => Network.IsOnline);
        Network.CameOnline += (_, _) => Sender.Trigger("after reconnecting", ignoreWait: true);
        Push = new PushService(Notifications, Settings);

        Location = new LocationService(Settings, Measurements);
        Photos = new PhotoService(Settings, Measurements);
        Intake = new IntakeStore(new CouchbaseIntakeRepository(Database), Outbox);
        Bags = new BagService(Data, Settings);
        Branches = new BranchDirectory(meta);
        Barcodes = new BarcodeImageService();
        Feedback = new ScanFeedbackService();
    }

    /// <summary>The offline-first data service (Week 10); ViewModels use it through this interface.</summary>
    public IShipmentDataService Data { get; }

    public OfflineShipmentDataService Offline { get; }

    public AppSession Session { get; }

    public ThemeManager Themes { get; }

    public TokenStorageService Tokens { get; }

    public DeviceIdentity DeviceId { get; }

    public CouchbaseDatabase Database { get; }

    public OutboxService Outbox { get; }

    public OutboxSender Sender { get; }

    public NotificationCenter Notifications { get; }

    public ConnectivityMonitor Network { get; }

    public PushService Push { get; }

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

    /// <summary>OF1: closes the Couchbase database when the app shuts down.</summary>
    public void Dispose()
    {
        Network.Dispose();
        Database.Dispose();
    }
}
