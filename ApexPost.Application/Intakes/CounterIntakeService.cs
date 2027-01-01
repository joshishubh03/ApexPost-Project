using ApexPost.Application.Abstractions;
using ApexPost.Application.Courier;

namespace ApexPost.Application.Intakes;

/// <summary>
/// Week 10: stores counter intakes sent by the Branch app. Repeated requests are handled before this service by the
/// API's Idempotency-Key middleware, so one outbox entry becomes one row.
/// </summary>
public sealed class CounterIntakeService(
    ICounterIntakeRepository intakes,
    ICourierShipmentRepository shipments,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public const int MaxNotesLength = 500;

    public async Task<CounterIntakeDetails> CreateAsync(CreateCounterIntakeCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var trackingNumber = (command.TrackingNumber ?? string.Empty).Trim().ToUpperInvariant();
        var now = clock.GetUtcNow();

        if (command.Notes is { Length: > MaxNotesLength })
        {
            throw new ArgumentException($"Notes can be at most {MaxNotesLength} characters.", nameof(command));
        }

        if ((command.Latitude is null) != (command.Longitude is null))
        {
            throw new ArgumentException("Send both latitude and longitude, or neither.", nameof(command));
        }

        if (command.Latitude is < -90 or > 90 || command.Longitude is < -180 or > 180)
        {
            throw new ArgumentException("The coordinates are out of range.", nameof(command));
        }

        if (command.AccuracyMetres is < 0)
        {
            throw new ArgumentException("Accuracy cannot be negative.", nameof(command));
        }

        // A device clock can be a little ahead; a capture time far in the future is a client bug.
        if (command.CapturedAtUtc > now.AddMinutes(10))
        {
            throw new ArgumentException("The capture time is in the future.", nameof(command));
        }

        var intake = new CounterIntakeDetails(
            Guid.NewGuid(),
            trackingNumber,
            command.Condition,
            string.IsNullOrWhiteSpace(command.Notes) ? null : command.Notes.Trim(),
            command.Latitude,
            command.Longitude,
            command.AccuracyMetres,
            command.CapturedAtUtc.ToUniversalTime(),
            now,
            string.IsNullOrWhiteSpace(command.DeviceId) ? null : command.DeviceId.Trim(),
            string.IsNullOrWhiteSpace(command.IdempotencyKey) ? null : command.IdempotencyKey.Trim());

        await unitOfWork.ExecuteUseCaseAsync(async () =>
        {
            if (!await shipments.ExistsAsync(trackingNumber, cancellationToken))
            {
                throw new ShipmentNotFoundException(trackingNumber);
            }

            intakes.Add(intake);
        }, cancellationToken);

        return intake;
    }

    public async Task<CounterIntakeDetails> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await intakes.GetAsync(id, cancellationToken) ?? throw new KeyNotFoundException($"No intake with id {id} exists.");
}
