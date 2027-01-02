namespace ApexPost.Infrastructure.Persistence.Entities;

/// <summary>Week 10: a counter intake from the Branch app (table Intakes). The photo stays on the device.</summary>
public sealed class CounterIntakeRow
{
    public Guid Id { get; set; }
    public string TrackingNumber { get; set; } = string.Empty;
    public string Condition { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AccuracyMetres { get; set; }
    public DateTime CapturedAtUtc { get; set; }
    public DateTime ReceivedAtUtc { get; set; }
    public string? DeviceId { get; set; }
    public string? IdempotencyKey { get; set; }
}

/// <summary>
/// Week 10: one processed Idempotency-Key (table IdempotencyKeys). A repeat of the same POST/PATCH gets the stored
/// response back instead of running again, so an outbox entry that is sent twice changes SQL Server once.
/// </summary>
public sealed class IdempotencyKeyRow
{
    /// <summary>The client's key: the Branch app sends its outbox entry id (a GUID).</summary>
    public string Key { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public string? DeviceId { get; set; }
    /// <summary>0 while the first request is still running; afterwards the HTTP status that was returned.</summary>
    public int StatusCode { get; set; }
    public string? ContentType { get; set; }
    public string? ResponseBody { get; set; }
    public string? Location { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}
