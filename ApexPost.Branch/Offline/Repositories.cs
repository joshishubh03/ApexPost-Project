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

public sealed class CouchbaseShipmentCacheRepository(CouchbaseDatabase db) : IShipmentCacheRepository
{
    /// <summary>
    /// D3: the database file is not encrypted (Community Edition), so the recipient's phone number is kept masked
    /// ("•••••••4567"); the full number is only shown when the shipment is loaded from the API.
    /// </summary>
    public static string MaskPhone(string phone) =>
        phone.Length <= 4 || phone.StartsWith('•') ? phone : new string('•', phone.Length - 4) + phone[^4..];

    public void Save(Shipment shipment) =>
        db.Save(db.Shipments, shipment.TrackingNumber, Shipment.CopyOf(shipment, phone: MaskPhone(shipment.RecipientPhone)), new Dictionary<string, object?>
        {
            ["trackingNumber"] = shipment.TrackingNumber,
            ["status"] = shipment.Status.ToString(),
            ["city"] = shipment.City,
            ["createdAt"] = shipment.CreatedAtUtc.ToUnixTimeMilliseconds()
        });

    public void SaveAll(IEnumerable<Shipment> shipments)
    {
        foreach (var shipment in shipments)
        {
            Save(shipment);
        }
    }

    public Shipment? Get(string trackingNumber) => db.Get<Shipment>(db.Shipments, trackingNumber);

    public IReadOnlyList<Shipment> GetAll() => db.GetAll<Shipment>(db.Shipments);

    public int Count => (int)db.Shipments.Count;

    public void Delete(string trackingNumber) => db.Delete(db.Shipments, trackingNumber);

    public void Clear() => db.DeleteAll(db.Shipments);

    public IDisposable Listen(Action changed) => db.Listen(db.Shipments, changed);
}

public sealed class CouchbaseIntakeRepository(CouchbaseDatabase db) : IIntakeRepository
{
    public void Save(IntakeRecord record) =>
        db.Save(db.Intakes, record.Id.ToString(), record, new Dictionary<string, object?>
        {
            ["trackingNumber"] = record.TrackingNumber,
            ["receivedAt"] = new DateTimeOffset(record.ReceivedAtLocal).ToUnixTimeMilliseconds()
        });

    public IReadOnlyList<IntakeRecord> GetAll() => db.GetAll<IntakeRecord>(db.Intakes);

    public IReadOnlyList<IntakeRecord> GetFor(string trackingNumber) =>
        db.Where<IntakeRecord>(db.Intakes, "trackingNumber", trackingNumber);
}

public sealed class CouchbaseOutboxRepository(CouchbaseDatabase db) : IOutboxRepository
{
    public void Save(OutboxEntry entry) =>
        db.Save(db.Outbox, entry.Id, entry, new Dictionary<string, object?>
        {
            ["state"] = entry.State.ToString(),
            ["createdAt"] = entry.CreatedAt.ToUnixTimeMilliseconds(),
            ["trackingNumber"] = entry.TrackingNumber
        });

    public OutboxEntry? Get(string id) => db.Get<OutboxEntry>(db.Outbox, id);

    public IReadOnlyList<OutboxEntry> GetWaiting() =>
        db.Where<OutboxEntry>(db.Outbox, "state", nameof(OutboxState.Waiting)).OrderBy(entry => entry.CreatedAt).ToList();

    public IReadOnlyList<OutboxEntry> GetAll() => db.GetAll<OutboxEntry>(db.Outbox).OrderBy(entry => entry.CreatedAt).ToList();

    public int WaitingCount => db.Count(db.Outbox, "state", nameof(OutboxState.Waiting));

    public void Delete(string id) => db.Delete(db.Outbox, id);

    public IDisposable Listen(Action changed) => db.Listen(db.Outbox, changed);
}

public sealed class CouchbaseNotificationRepository(CouchbaseDatabase db) : INotificationRepository
{
    public const int MaxKept = 50;

    public void Add(AppNotification notification)
    {
        db.Save(db.Notifications, notification.Id, notification, new Dictionary<string, object?>
        {
            ["receivedAt"] = notification.ReceivedAt.ToUnixTimeMilliseconds(),
            ["isRead"] = notification.IsRead
        });

        // PN5: keep the last 50.
        foreach (var old in GetAll().Skip(MaxKept))
        {
            db.Delete(db.Notifications, old.Id);
        }
    }

    public IReadOnlyList<AppNotification> GetAll() =>
        db.GetAll<AppNotification>(db.Notifications).OrderByDescending(notification => notification.ReceivedAt).ToList();

    public int UnreadCount => GetAll().Count(notification => !notification.IsRead);

    public void MarkRead(string id)
    {
        if (db.Get<AppNotification>(db.Notifications, id) is { IsRead: false } notification)
        {
            notification.IsRead = true;
            Save(notification);
        }
    }

    public void MarkAllRead()
    {
        foreach (var notification in GetAll().Where(notification => !notification.IsRead))
        {
            notification.IsRead = true;
            Save(notification);
        }
    }

    public void Clear() => db.DeleteAll(db.Notifications);

    public IDisposable Listen(Action changed) => db.Listen(db.Notifications, changed);

    private void Save(AppNotification notification) =>
        db.Save(db.Notifications, notification.Id, notification, new Dictionary<string, object?>
        {
            ["receivedAt"] = notification.ReceivedAt.ToUnixTimeMilliseconds(),
            ["isRead"] = notification.IsRead
        });
}

public sealed class CouchbaseMetaRepository(CouchbaseDatabase db) : IMetaRepository
{
    public string? Get(string key) => db.Get<string>(db.Meta, key);

    public void Set(string key, string value) => db.Save(db.Meta, key, value);
}
