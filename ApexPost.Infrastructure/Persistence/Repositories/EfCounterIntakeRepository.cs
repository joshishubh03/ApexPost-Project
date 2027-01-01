using ApexPost.Application.Intakes;
using ApexPost.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Infrastructure.Persistence.Repositories;

/// <summary>EF Core adapter for <see cref="ICounterIntakeRepository"/> (writes are staged; the unit of work commits).</summary>
public sealed class EfCounterIntakeRepository(ApexPostDbContext context) : ICounterIntakeRepository
{
    public void Add(CounterIntakeDetails intake)
    {
        ArgumentNullException.ThrowIfNull(intake);
        context.CounterIntakes.Add(new CounterIntakeRow
        {
            Id = intake.Id,
            TrackingNumber = intake.TrackingNumber,
            Condition = intake.Condition.ToString(),
            Notes = intake.Notes,
            Latitude = intake.Latitude,
            Longitude = intake.Longitude,
            AccuracyMetres = intake.AccuracyMetres,
            CapturedAtUtc = intake.CapturedAtUtc.UtcDateTime,
            ReceivedAtUtc = intake.ReceivedAtUtc.UtcDateTime,
            DeviceId = intake.DeviceId,
            IdempotencyKey = intake.IdempotencyKey
        });
    }

    public async Task<CounterIntakeDetails?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await context.CounterIntakes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        return row is null
            ? null
            : new CounterIntakeDetails(
                row.Id,
                row.TrackingNumber,
                Enum.Parse<ParcelCondition>(row.Condition),
                row.Notes,
                row.Latitude,
                row.Longitude,
                row.AccuracyMetres,
                new DateTimeOffset(DateTime.SpecifyKind(row.CapturedAtUtc, DateTimeKind.Utc)),
                new DateTimeOffset(DateTime.SpecifyKind(row.ReceivedAtUtc, DateTimeKind.Utc)),
                row.DeviceId,
                row.IdempotencyKey);
    }
}
