namespace ApexPost.Application.Intakes;

/// <summary>Condition of a parcel received at the branch counter (Branch app UC2).</summary>
public enum ParcelCondition
{
    Good,
    Damaged,
    Wet,
    Opened
}

/// <summary>
/// Week 10: a counter intake sent by the Branch app (often from its offline outbox). The photo stays on the device;
/// only the facts about the intake reach SQL Server.
/// </summary>
public sealed record CreateCounterIntakeCommand(
    string TrackingNumber,
    ParcelCondition Condition,
    string? Notes,
    double? Latitude,
    double? Longitude,
    double? AccuracyMetres,
    DateTimeOffset CapturedAtUtc,
    string? DeviceId,
    string? IdempotencyKey);

/// <summary>A stored counter intake.</summary>
public sealed record CounterIntakeDetails(
    Guid Id,
    string TrackingNumber,
    ParcelCondition Condition,
    string? Notes,
    double? Latitude,
    double? Longitude,
    double? AccuracyMetres,
    DateTimeOffset CapturedAtUtc,
    DateTimeOffset ReceivedAtUtc,
    string? DeviceId,
    string? IdempotencyKey);

/// <summary>Persistence port for counter intakes (the unit of work commits).</summary>
public interface ICounterIntakeRepository
{
    void Add(CounterIntakeDetails intake);

    Task<CounterIntakeDetails?> GetAsync(Guid id, CancellationToken cancellationToken = default);
}
