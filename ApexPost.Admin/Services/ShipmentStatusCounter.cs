namespace ApexPost.Admin.Services;

/// <summary>
/// Week 6 A4 (DEBUGGING-LOG.md, investigation 2): the dashboard needs one count per shipment status. It used to ask
/// for them one after another, so the page waited for six API round trips (twelve SQL queries) in a row. The counts
/// are independent, so they are now requested together and the page waits only as long as the slowest one.
/// </summary>
public static class ShipmentStatusCounter
{
    /// <summary>Counts every value of <typeparamref name="TStatus"/> concurrently; null if any count failed.</summary>
    public static async Task<Dictionary<TStatus, int>?> CountAllAsync<TStatus>(Func<TStatus, Task<int?>> countOne)
        where TStatus : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(countOne);

        var statuses = Enum.GetValues<TStatus>();
        var counts = await Task.WhenAll(statuses.Select(countOne));
        if (Array.Exists(counts, count => count is null))
        {
            return null;
        }

        return statuses.Zip(counts).ToDictionary(pair => pair.First, pair => pair.Second.GetValueOrDefault());
    }
}
