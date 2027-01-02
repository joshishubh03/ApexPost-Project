using System.Text.Json;
using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;
using ApexPost.Branch.Security;
using ApexPost.Branch.Services;

namespace ApexPost.BranchTests;

/// <summary>Keeps JSON copies, like the Couchbase repositories: a change counts only after Save.</summary>
internal class InMemoryStore<T>(Func<T, string> keyOf)
    where T : class
{
    private readonly Dictionary<string, string> documents = new(StringComparer.Ordinal);

    public void Save(T item) => documents[keyOf(item)] = JsonSerializer.Serialize(item);

    public T? Get(string id) => documents.TryGetValue(id, out var json) ? JsonSerializer.Deserialize<T>(json) : null;

    public IReadOnlyList<T> GetAll() => documents.Values.Select(json => JsonSerializer.Deserialize<T>(json)!).ToList();

    public void Delete(string id) => documents.Remove(id);

    public void Clear() => documents.Clear();

    public int Count => documents.Count;

    public IDisposable Listen(Action changed) => new Nothing();

    private sealed class Nothing : IDisposable
    {
        public void Dispose()
        {
        }
    }
}

internal sealed class FakeOutboxRepository() : InMemoryStore<OutboxEntry>(entry => entry.Id), IOutboxRepository
{
    public IReadOnlyList<OutboxEntry> GetWaiting() => GetAll().Where(entry => entry.State == OutboxState.Waiting).OrderBy(entry => entry.CreatedAt).ToList();

    public int WaitingCount => GetWaiting().Count;
}

internal sealed class FakeShipmentCache() : InMemoryStore<Shipment>(shipment => shipment.TrackingNumber), IShipmentCacheRepository
{
    public void SaveAll(IEnumerable<Shipment> shipments)
    {
        foreach (var shipment in shipments)
        {
            Save(shipment);
        }
    }
}

internal sealed class FakeNotificationRepository() : InMemoryStore<AppNotification>(notification => notification.Id), INotificationRepository
{
    public void Add(AppNotification notification) => Save(notification);

    public int UnreadCount => GetAll().Count(notification => !notification.IsRead);

    public void MarkRead(string id)
    {
        if (Get(id) is { } notification)
        {
            notification.IsRead = true;
            Save(notification);
        }
    }

    public void MarkAllRead()
    {
        foreach (var notification in GetAll())
        {
            MarkRead(notification.Id);
        }
    }
}

internal sealed class FakeMeta : IMetaRepository
{
    private readonly Dictionary<string, string> values = [];

    public string? Get(string key) => values.GetValueOrDefault(key);

    public void Set(string key, string value) => values[key] = value;
}

/// <summary>
/// Answers like the API: the first answer of an Idempotency-Key is stored and replayed, except the ones the API
/// forgets (no answer, 5xx, 401).
/// </summary>
internal sealed class FakeApi(Func<OutboxEntry, SendResult> answer) : IOutboxTransport
{
    private readonly Dictionary<string, SendResult> stored = [];

    public Func<OutboxEntry, SendResult> Answer { get; set; } = answer;

    public Func<Task>? BeforeAnswer { get; set; }

    public List<(string Key, string TrackingNumber, OutboxOperation Operation, string? IfMatch)> Requests { get; } = [];

    public async Task<SendResult> SendAsync(OutboxEntry entry, string deviceId, CancellationToken cancellationToken)
    {
        Requests.Add((entry.Id, entry.TrackingNumber, entry.Operation, entry.ExpectedVersion));
        if (BeforeAnswer is { } before)
        {
            await before();
        }

        if (stored.TryGetValue(entry.Id, out var first))
        {
            return first;
        }

        var result = Answer(entry);
        if (result.Outcome is not (SendOutcome.RetryLater or SendOutcome.Unauthorized))
        {
            stored[entry.Id] = result;
        }

        return result;
    }
}

/// <summary>An outbox, its sender and the fakes around them.</summary>
internal sealed class OutboxFixture
{
    public OutboxFixture(Func<OutboxEntry, SendResult> answer)
    {
        Api = new FakeApi(answer);
        Outbox = new OutboxService(Repository);
        Notifications = new NotificationCenter(NotificationList);
        Sender = new OutboxSender(Outbox, Cache, Api, new DeviceIdentity(), Notifications, () => Online);
    }

    /// <summary>Starts offline, so entries can be queued before anything is sent.</summary>
    public bool Online { get; set; }

    public FakeOutboxRepository Repository { get; } = new();

    public FakeShipmentCache Cache { get; } = new();

    public FakeNotificationRepository NotificationList { get; } = new();

    public FakeApi Api { get; }

    public OutboxService Outbox { get; }

    public NotificationCenter Notifications { get; }

    public OutboxSender Sender { get; }

    public OutboxEntry Queue(OutboxOperation operation, string trackingNumber, string? version = null) =>
        Outbox.Enqueue(operation, trackingNumber, new { status = "InTransit" }, "test", version);
}
