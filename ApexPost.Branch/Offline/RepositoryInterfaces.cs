using ApexPost.Branch.Models;

namespace ApexPost.Branch.Offline;

// Week 10 (OF1): repository interfaces over the Couchbase collections. Services use these; ViewModels never touch
// Couchbase (Couchbase MAUI 10 MVVM Service Layer Guide: database -> repositories -> services -> ViewModels).

/// <summary>Read cache of shipments (collection <c>shipments</c>).</summary>
public interface IShipmentCacheRepository
{
    void Save(Shipment shipment);

    void SaveAll(IEnumerable<Shipment> shipments);

    Shipment? Get(string trackingNumber);

    IReadOnlyList<Shipment> GetAll();

    int Count { get; }

    void Delete(string trackingNumber);

    void Clear();

    IDisposable Listen(Action changed);
}

/// <summary>Counter intakes kept on the device (collection <c>intakes</c>).</summary>
public interface IIntakeRepository
{
    void Save(IntakeRecord record);

    IReadOnlyList<IntakeRecord> GetAll();

    IReadOnlyList<IntakeRecord> GetFor(string trackingNumber);
}

/// <summary>Changes waiting for the API (collection <c>outbox</c>).</summary>
public interface IOutboxRepository
{
    void Save(OutboxEntry entry);

    OutboxEntry? Get(string id);

    /// <summary>Waiting entries, oldest first.</summary>
    IReadOnlyList<OutboxEntry> GetWaiting();

    IReadOnlyList<OutboxEntry> GetAll();

    int WaitingCount { get; }

    void Delete(string id);

    IDisposable Listen(Action changed);
}

/// <summary>The in-app notification list (collection <c>notifications</c>), newest first, at most 50.</summary>
public interface INotificationRepository
{
    void Add(AppNotification notification);

    IReadOnlyList<AppNotification> GetAll();

    int UnreadCount { get; }

    void MarkRead(string id);

    void MarkAllRead();

    void Clear();

    IDisposable Listen(Action changed);
}

/// <summary>Small values (collection <c>meta</c>): "last updated" times and one-off flags.</summary>
public interface IMetaRepository
{
    string? Get(string key);

    void Set(string key, string value);
}
