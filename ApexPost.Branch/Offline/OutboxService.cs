using System.Text.Json;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Offline;

/// <summary>
/// Week 10 (OF3): adds changes to the outbox and answers "how many are waiting". Every entry is saved in Couchbase
/// before anything is sent, so it survives the app being closed. The sender is started after each new entry.
/// </summary>
public sealed class OutboxService(IOutboxRepository repository)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    /// <summary>Raised after an entry was added (the sender listens and starts).</summary>
    public event EventHandler? EntryAdded;

    public int WaitingCount => Safe(() => repository.WaitingCount, 0);

    public int NeedsAttentionCount => Safe(() => repository.GetAll().Count(entry => entry.State != OutboxState.Waiting), 0);

    public IReadOnlyList<OutboxEntry> GetAll() => Safe(repository.GetAll, []);

    public OutboxEntry? Get(string id) => repository.Get(id);

    public IDisposable Listen(Action changed) => repository.Listen(changed);

    public OutboxEntry Enqueue(OutboxOperation operation, string trackingNumber, object payload, string summary, string? expectedVersion = null, string? id = null)
    {
        var entry = new OutboxEntry
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Operation = operation,
            TrackingNumber = trackingNumber,
            Payload = JsonSerializer.Serialize(payload, JsonOptions),
            Summary = summary,
            ExpectedVersion = expectedVersion,
            CreatedAt = DateTimeOffset.Now
        };
        repository.Save(entry);
        EntryAdded?.Invoke(this, EventArgs.Empty);
        return entry;
    }

    public void Update(OutboxEntry entry) => repository.Save(entry);

    public void Remove(string id) => repository.Delete(id);

    /// <summary>"Send mine again" (OF6) or "Try again" on a Failed entry: back to Waiting with a fresh attempt count.</summary>
    public void Retry(OutboxEntry entry, string? newExpectedVersion = null)
    {
        entry.State = OutboxState.Waiting;
        entry.Attempts = 0;
        entry.NextAttemptAt = null;
        entry.LastError = null;
        if (newExpectedVersion is not null)
        {
            entry.ExpectedVersion = newExpectedVersion;
        }

        repository.Save(entry);
        EntryAdded?.Invoke(this, EventArgs.Empty);
    }

    public static T? ReadPayload<T>(OutboxEntry entry) => JsonSerializer.Deserialize<T>(entry.Payload, JsonOptions);

    private static T Safe<T>(Func<T> read, T fallback)
    {
        try
        {
            return read();
        }
        catch (Exception)
        {
            return fallback;
        }
    }
}
