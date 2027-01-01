namespace ApexPost.Branch.Navigation;

/// <summary>
/// Shell routes. The flyout items (dashboard, shipments, newshipment, settings) are absolute ("//shipments"); the
/// pages below are registered with Routing.RegisterRoute and pushed with relative URIs and query parameters
/// (route table in WEEK9-DESIGN.md).
/// </summary>
public static class Routes
{
    public const string Dashboard = "dashboard";
    public const string Shipments = "shipments";
    public const string NewShipment = "newshipment";
    public const string Settings = "settings";

    public const string ShipmentDetails = "shipment-details";
    public const string ShipmentEdit = "shipment-edit";
    public const string Scanner = "scanner";
    public const string Intake = "intake";
    public const string DispatchBag = "dispatch-bag";
    public const string BagSummary = "bag-summary";
    public const string Label = "label";
    public const string CsvImport = "csv-import";
    public const string BranchFinder = "branch-finder";
    public const string DayReport = "day-report";

    // Week 10
    public const string Notifications = "notifications";
    public const string Outbox = "outbox";

    /// <summary>Query parameter names.</summary>
    public static class Query
    {
        public const string TrackingNumber = "trackingNumber";
        public const string NewTrackingNumber = "newTrackingNumber";
        public const string Purpose = "purpose";
        public const string Scanned = "scanned";
        public const string ScannedCount = "scannedCount";
        public const string Bag = "bag";
    }

    public static string Encode(string value) => Uri.EscapeDataString(value);

    /// <summary>Reads a string query value (URI values may arrive still escaped).</summary>
    public static string? ReadString(IDictionary<string, object> query, string key) =>
        query.TryGetValue(key, out var value) && value is string text && text.Length > 0 ? Uri.UnescapeDataString(text) : null;
}

/// <summary>
/// Lets Shell create a registered page through our own factory, so the page gets its ViewModel and the app's services
/// through the constructor (there is no DI container in this app).
/// </summary>
public sealed class PageRouteFactory(Func<Page> create) : RouteFactory
{
    public override Element GetOrCreate() => create();

    public override Element GetOrCreate(IServiceProvider services) => create();
}
