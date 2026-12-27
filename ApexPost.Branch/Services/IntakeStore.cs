using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Intake records (UC2) kept on the device in AppDataDirectory/intake-records.json; the photos are files in
/// AppDataDirectory/intake-photos. The API has no endpoint for them (WEEK9-DESIGN.md, "API gaps").
/// </summary>
public sealed class IntakeStore
{
    private readonly JsonFileStore<IntakeRecord> store = new("intake-records.json");

    public async Task<IntakeRecord?> GetLatestForAsync(string trackingNumber) =>
        (await store.GetAllAsync())
            .Where(record => string.Equals(record.TrackingNumber, trackingNumber, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(record => record.ReceivedAtLocal)
            .FirstOrDefault();

    public async Task<IReadOnlyList<IntakeRecord>> GetForDateAsync(DateTime date) =>
        (await store.GetAllAsync())
            .Where(record => record.ReceivedAtLocal.Date == date.Date)
            .OrderBy(record => record.ReceivedAtLocal)
            .ToList();

    public Task AddAsync(IntakeRecord record) => store.UpdateAsync(list => list.Add(record));

    /// <summary>D2: deletes photo files older than the kept period; the records stay, without a photo.</summary>
    public async Task DeleteOldPhotosAsync(int keepDays)
    {
        try
        {
            var cutoff = DateTime.Now.AddDays(-keepDays);
            await store.UpdateAsync(list =>
            {
                foreach (var record in list.Where(record => record.ReceivedAtLocal < cutoff && record.PhotoPath is not null))
                {
                    PhotoService.Delete(record.PhotoPath);
                    record.PhotoPath = null;
                }
            });

            // Photos that were taken but never saved with a record.
            if (Directory.Exists(PhotoService.PhotoFolder))
            {
                var kept = (await store.GetAllAsync()).Select(record => record.PhotoPath).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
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
    }
}
