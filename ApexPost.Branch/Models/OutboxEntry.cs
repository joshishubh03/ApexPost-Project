using System.Text.Json.Serialization;

namespace ApexPost.Branch.Models;

/// <summary>What an outbox entry asks the API to do.</summary>
public enum OutboxOperation
{
    /// <summary>POST api/v2/shipments.</summary>
    CreateShipment,

    /// <summary>PATCH api/v2/shipments/{trackingNumber}/status (with If-Match).</summary>
    ChangeStatus,

    /// <summary>POST api/intakes.</summary>
    CreateIntake
}

/// <summary>Where an outbox entry is. Sent entries are removed from the outbox.</summary>
public enum OutboxState
{
    /// <summary>Waiting to send (also after a network error or 5xx, until its next attempt time).</summary>
    Waiting,

    /// <summary>The API refused it (400/403/404): it is not retried; the reason is in <see cref="OutboxEntry.LastError"/>.</summary>
    Failed,

    /// <summary>409: the shipment changed on the server. The user keeps the server's version or sends this again.</summary>
    Conflict
}

/// <summary>
/// Week 10 (OF3): one change made on the device, kept in the Couchbase outbox until the API has it.
/// <see cref="Id"/> (a new GUID) is also the Idempotency-Key, so a resend after a lost reply is not stored twice.
/// </summary>
public sealed class OutboxEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public OutboxOperation Operation { get; set; }

    public string TrackingNumber { get; set; } = string.Empty;

    /// <summary>The JSON body sent to the API.</summary>
    public string Payload { get; set; } = "{}";

    /// <summary>Short text for the outbox and conflict lists ("Status → In transit").</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>For a status change: the shipment version the device last saw, sent as If-Match.</summary>
    public string? ExpectedVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public int Attempts { get; set; }

    public string? LastError { get; set; }

    public OutboxState State { get; set; } = OutboxState.Waiting;

    /// <summary>After a network error or 5xx: not before this time (growing wait).</summary>
    public DateTimeOffset? NextAttemptAt { get; set; }

    /// <summary>For a conflict: the server's current shipment (JSON of <see cref="Shipment"/>) from the 409 answer.</summary>
    public string? ServerShipmentJson { get; set; }

    [JsonIgnore]
    public string CreatedText => CreatedAt.LocalDateTime.ToString("dd MMM HH:mm:ss");

    [JsonIgnore]
    public bool IsConflict => State == OutboxState.Conflict;

    [JsonIgnore]
    public bool IsFailed => State == OutboxState.Failed;

    [JsonIgnore]
    public bool HasError => !string.IsNullOrEmpty(LastError);

    /// <summary>OF6: "Server: In transit, changed 01 Jan 18:20" from the shipment in the 409 answer.</summary>
    [JsonIgnore]
    public string ServerText
    {
        get
        {
            if (string.IsNullOrEmpty(ServerShipmentJson))
            {
                return "Server: the shipment already exists or changed (details not sent).";
            }

            try
            {
                var server = System.Text.Json.JsonSerializer.Deserialize<Shipment>(ServerShipmentJson);
                return server is null
                    ? "Server: unknown"
                    : $"Server: {server.StatusText}, changed {server.UpdatedAtUtc.LocalDateTime:dd MMM HH:mm}";
            }
            catch (System.Text.Json.JsonException)
            {
                return "Server: unknown";
            }
        }
    }

    [JsonIgnore]
    public string YourText => $"Yours: {Summary} (saved {CreatedText})";

    [JsonIgnore]
    public string StateText => State switch
    {
        OutboxState.Waiting when Attempts > 0 => $"Waiting (tried {Attempts}×)",
        OutboxState.Waiting => "Waiting to send",
        OutboxState.Failed => "Failed",
        _ => "Conflict"
    };
}
