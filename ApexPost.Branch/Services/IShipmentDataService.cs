using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Everything the app can ask of the back end. Only ViewModels use it; pages never do. Two implementations return
/// the same shapes: <see cref="InMemoryShipmentDataService"/> (Week 7 sample data) and
/// <see cref="ApiShipmentDataService"/> (Week 8, the live API through the typed client). Every failure is a
/// <see cref="DataServiceException"/>.
/// </summary>
public interface IShipmentDataService
{
    /// <summary>"Live ApexPost API" or "In-memory sample data", shown in Settings.</summary>
    string SourceName { get; }

    /// <summary>Raised (on the UI thread) after a shipment was created, changed or deleted, so lists can refresh.</summary>
    event EventHandler? ShipmentsChanged;

    Task<SignedInUser> SignInAsync(string userName, string password, CancellationToken cancellationToken = default);

    /// <summary>Forgets the token (it only ever lived in memory).</summary>
    void SignOut();

    Task<DashboardStats> GetDashboardStatsAsync(CancellationToken cancellationToken = default);

    Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default);

    Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScanEntry>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default);

    Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default);

    Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default);

    Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default);

    Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default);

    /// <summary>Testing aid (Settings, Debug builds): replace the token with an invalid one, so the next call gets 401.</summary>
    void InvalidateSessionForTesting();
}
