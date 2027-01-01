using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;

namespace ApexPost.Branch.Services;

/// <summary>
/// Intake records (UC2). Week 10 (OF3): each record is saved in the Couchbase intakes collection first and an outbox
/// entry sends it to POST api/intakes (tracking number, condition, notes, location, captured time). The photo stays
/// on the device in AppDataDirectory/intake-photos. Records saved by the Week 9 version (intake-records.json) are moved
/// into Couchbase once, without sending them.
/// </summary>
public sealed class IntakeStore(IIntakeRepository repository, OutboxService outbox)
{
    private const string OldFileName = "intake-records.json";

    public Task<IntakeRecord?> GetLatestForAsync(string trackingNumber) =>
        Task.FromResult(repository.GetFor(trackingNumber.ToUpperInvariant())
            .OrderByDescending(record => record.ReceivedAtLocal)
            .FirstOrDefault());

    public Task<IReadOnlyList<IntakeRecord>> GetForDateAsync(DateTime date) =>
        Task.FromResult<IReadOnlyList<IntakeRecord>>(repository.GetAll()
            .Where(record => record.ReceivedAtLocal.Date == date.Date)
            .OrderBy(record => record.ReceivedAtLocal)
            .ToList());

    /// <summary>Saves locally, then queues the API call (the same GUID is the record id and, later, the outbox key).</summary>
    public Task AddAsync(IntakeRecord record)
    {
        record.TrackingNumber = record.TrackingNumber.ToUpperInvariant();
        repository.Save(record);
        outbox.Enqueue(OutboxOperation.CreateIntake, record.TrackingNumber, new
        {
            trackingNumber = record.TrackingNumber,
            condition = record.Condition.ToString(),
            notes = record.Notes,
            latitude = record.Latitude,
            longitude = record.Longitude,
            accuracy = record.AccuracyMetres,
            capturedAt = new DateTimeOffset(record.ReceivedAtLocal)
        }, $"Counter intake ({record.Condition})", id: record.Id.ToString());
        return Task.CompletedTask;
    }

    /// <summary>Moves Week 9 records from intake-records.json into Couchbase once, then renames the old file.</summary>
    public async Task ImportWeek9RecordsAsync()
    {
        try
        {
            var path = Path.Combine(FileSystem.AppDataDirectory, OldFileName);
            if (!File.Exists(path))
            {
                return;
            }

            foreach (var record in await new JsonFileStore<IntakeRecord>(OldFileName).GetAllAsync())
            {
                repository.Save(record);
            }

            File.Move(path, path + ".imported", overwrite: true);
        }
        catch (Exception)
        {
            // The old file stays; the import is tried again at the next start.
        }
    }

    /// <summary>D2 (Week 9): deletes photo files older than the kept period; the records stay, without a photo.</summary>
    public Task DeleteOldPhotosAsync(int keepDays)
    {
        try
        {
            var cutoff = DateTime.Now.AddDays(-keepDays);
            var all = repository.GetAll();
            foreach (var record in all.Where(record => record.ReceivedAtLocal < cutoff && record.PhotoPath is not null))
            {
                PhotoService.Delete(record.PhotoPath);
                record.PhotoPath = null;
                repository.Save(record);
            }

            // Photos that were taken but never saved with a record.
            if (Directory.Exists(PhotoService.PhotoFolder))
            {
                var kept = all.Select(record => record.PhotoPath).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var file in Directory.EnumerateFiles(PhotoService.PhotoFolder))
                {
                    if (!kept.Contains(file) && File.GetLastWriteTime(file) < DateTime.Now.AddDays(-1))
                    {
                        PhotoService.Delete(file);
                    }
                }
            }
        }
        catch (Exception)
        {
            // Clean-up must never stop the app from starting.
        }

        return Task.CompletedTask;
    }
}
