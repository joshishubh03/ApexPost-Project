using ApexPost.Branch.Models;

namespace ApexPost.Branch.Offline;

/// <summary>What happened to one outbox send.</summary>
public enum SendOutcome
{
    /// <summary>2xx, or the API replayed the first answer for this Idempotency-Key.</summary>
    Sent,

    /// <summary>400, 403, 404 or 422: the API will never accept this entry as it is.</summary>
    Rejected,

    /// <summary>401: the session ended; sending pauses until the user signs in again.</summary>
    Unauthorized,

    /// <summary>409: the shipment changed on the server (or the entry's key is still being processed).</summary>
    Conflict,

    /// <summary>No connection, a timeout, 429 or 5xx: try again later.</summary>
    RetryLater
}

/// <summary>The result of one send: the outcome, a short reason and, when the API sent one, a shipment.</summary>
public sealed record SendResult(SendOutcome Outcome, string Reason, Shipment? Shipment = null, int StatusCode = 0, TimeSpan? RetryAfter = null);

/// <summary>
/// Sends one outbox entry to the API with the headers Idempotency-Key (the entry id), X-Device-Id and, for a status
/// change, If-Match. Implemented by <see cref="Services.ApiShipmentDataService"/> (and by the sample-data service).
/// </summary>
public interface IOutboxTransport
{
    Task<SendResult> SendAsync(OutboxEntry entry, string deviceId, CancellationToken cancellationToken);
}
