using System.Text.Json;
using Couchbase.Lite;
using Couchbase.Lite.Query;
using QueryMeta = Couchbase.Lite.Query.Meta;

namespace ApexPost.Branch.Offline;

/// <summary>
/// Week 10 (OF1): the one Couchbase Lite database of the app, created once (singleton, see App) and closed on
/// shutdown. Five collections in the default scope:
/// <list type="bullet">
/// <item><c>shipments</c> - read cache of the API's shipments (and shipments created offline);</item>
/// <item><c>intakes</c> - counter intakes (Week 9 UC2), kept on the device;</item>
/// <item><c>outbox</c> - changes waiting to be sent to the API;</item>
/// <item><c>notifications</c> - the in-app notification list (Firebase messages and the app's own);</item>
/// <item><c>meta</c> - small values such as "last updated" times.</item>
/// </list>
/// Each document keeps its model as JSON in a <c>json</c> property, plus the few properties that are indexed or
/// filtered on (tracking number, status, state, created time). Repositories are the only callers; ViewModels never
/// see this class. Couchbase Lite Community Edition does not encrypt the file, so no secret is ever stored here
/// (tokens live in SecureStorage) and only the shipment fields in WEEK10-DESIGN.md (D3) are kept.
/// </summary>
public sealed class CouchbaseDatabase : IDisposable
{
    public const string DatabaseName = "apexpost-branch";
    private const string JsonProperty = "json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Database database;
    private bool disposed;

    public CouchbaseDatabase()
        : this(FileSystem.AppDataDirectory)
    {
    }

    public CouchbaseDatabase(string directory)
    {
        database = new Database(DatabaseName, new DatabaseConfiguration { Directory = directory });

        Shipments = GetOrCreate("shipments");
        Intakes = GetOrCreate("intakes");
        Outbox = GetOrCreate("outbox");
        Notifications = GetOrCreate("notifications");
        Meta = GetOrCreate("meta");

        // OF1: indexes on tracking number and status (shipments and intakes), and on the outbox state and age so
        // "Waiting to send (n)" and "oldest first" stay cheap as the outbox grows.
        CreateValueIndex(Shipments, "idx_shipments_tracking", "trackingNumber");
        CreateValueIndex(Shipments, "idx_shipments_status", "status");
        CreateValueIndex(Intakes, "idx_intakes_tracking", "trackingNumber");
        CreateValueIndex(Outbox, "idx_outbox_state_created", "state", "createdAt");
        CreateValueIndex(Notifications, "idx_notifications_received", "receivedAt");
    }

    public Collection Shipments { get; }

    public Collection Intakes { get; }

    public Collection Outbox { get; }

    public Collection Notifications { get; }

    public Collection Meta { get; }

    /// <summary>Where the database file lives (shown in Settings, used for the D3 storage measurement).</summary>
    public string Path => database.Path ?? string.Empty;

    /// <summary>Saves <paramref name="model"/> as JSON in document <paramref name="id"/>, with extra queryable properties.</summary>
    public void Save<T>(Collection collection, string id, T model, IReadOnlyDictionary<string, object?>? properties = null)
    {
        ThrowIfDisposed();
        using var existing = collection.GetDocument(id);
        using var document = existing?.ToMutable() ?? new MutableDocument(id);
        document.SetString(JsonProperty, JsonSerializer.Serialize(model, JsonOptions));
        if (properties is not null)
        {
            foreach (var (name, value) in properties)
            {
                document.SetValue(name, value);
            }
        }

        collection.Save(document);
    }

    public T? Get<T>(Collection collection, string id)
    {
        ThrowIfDisposed();
        using var document = collection.GetDocument(id);
        var json = document?.GetString(JsonProperty);
        return json is null ? default : JsonSerializer.Deserialize<T>(json, JsonOptions);
    }

    /// <summary>Every model in the collection. The collections are small (the outbox and notifications are capped).</summary>
    public List<T> GetAll<T>(Collection collection)
    {
        ThrowIfDisposed();
        using var query = QueryBuilder
            .Select(SelectResult.Property(JsonProperty))
            .From(DataSource.Collection(collection));
        var items = new List<T>();
        foreach (var result in query.Execute())
        {
            if (result.GetString(JsonProperty) is { } json && JsonSerializer.Deserialize<T>(json, JsonOptions) is { } item)
            {
                items.Add(item);
            }
        }

        return items;
    }

    /// <summary>Models whose <paramref name="property"/> equals <paramref name="value"/>, using the property's index.</summary>
    public List<T> Where<T>(Collection collection, string property, string value)
    {
        ThrowIfDisposed();
        using var query = QueryBuilder
            .Select(SelectResult.Property(JsonProperty))
            .From(DataSource.Collection(collection))
            .Where(Expression.Property(property).EqualTo(Expression.String(value)));
        var items = new List<T>();
        foreach (var result in query.Execute())
        {
            if (result.GetString(JsonProperty) is { } json && JsonSerializer.Deserialize<T>(json, JsonOptions) is { } item)
            {
                items.Add(item);
            }
        }

        return items;
    }

    /// <summary>Number of documents whose <paramref name="property"/> equals <paramref name="value"/>.</summary>
    public int Count(Collection collection, string property, string value)
    {
        ThrowIfDisposed();
        using var query = QueryBuilder
            .Select(SelectResult.Expression(QueryMeta.ID))
            .From(DataSource.Collection(collection))
            .Where(Expression.Property(property).EqualTo(Expression.String(value)));
        return query.Execute().AllResults().Count;
    }

    public void Delete(Collection collection, string id)
    {
        ThrowIfDisposed();
        using var document = collection.GetDocument(id);
        if (document is not null)
        {
            collection.Delete(document);
        }
    }

    /// <summary>Removes every document of the collection (used by "Clear" and when the signed-in user changes).</summary>
    public void DeleteAll(Collection collection)
    {
        ThrowIfDisposed();
        using var query = QueryBuilder.Select(SelectResult.Expression(QueryMeta.ID)).From(DataSource.Collection(collection));
        var ids = query.Execute().AllResults().Select(result => result.GetString(0)).OfType<string>().ToList();
        database.InBatch(() =>
        {
            foreach (var id in ids)
            {
                collection.Purge(id);
            }
        });
    }

    /// <summary>
    /// OF7: raises <paramref name="changed"/> (on the UI thread) whenever a document of the collection changes.
    /// Dispose the returned object when the page closes; that removes the Couchbase listener.
    /// </summary>
    public IDisposable Listen(Collection collection, Action changed)
    {
        ThrowIfDisposed();
        var token = collection.AddChangeListener((_, _) => MainThread.BeginInvokeOnMainThread(changed));
        return new ListenerSubscription(token);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        foreach (var collection in new[] { Shipments, Intakes, Outbox, Notifications, Meta })
        {
            collection.Dispose();
        }

        database.Close();
        database.Dispose();
    }

    private Collection GetOrCreate(string name) =>
        database.GetCollection(name, Collection.DefaultScopeName) ?? database.CreateCollection(name, Collection.DefaultScopeName);

    private static void CreateValueIndex(Collection collection, string name, params string[] properties)
    {
        // CreateIndex is a no-op when an identical index already exists.
        var items = properties.Select(property => ValueIndexItem.Expression(Expression.Property(property))).ToArray();
        collection.CreateIndex(name, IndexBuilder.ValueIndex(items));
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(disposed, this);

    private sealed class ListenerSubscription(ListenerToken token) : IDisposable
    {
        private bool removed;

        public void Dispose()
        {
            if (!removed)
            {
                removed = true;
                token.Remove();
            }
        }
    }
}
