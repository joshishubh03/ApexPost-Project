using System.Text.Json;
using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;

namespace ApexPost.Branch.Services;

/// <summary>
/// The branch list (UC6). Week 10 (OF2): read from the Couchbase meta collection first; the list shipped with the app
/// (Resources/Raw/branches.json) is read only when the device has no copy yet, and is then saved to Couchbase.
/// </summary>
public sealed class BranchDirectory(IMetaRepository meta)
{
    public const string CacheKey = "branches.v1";
    public const string CachedAtKey = "branches.cached-at";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    private IReadOnlyList<BranchInfo>? branches;

    /// <summary>When the branch list was saved on this device ("Last updated" on the branch finder).</summary>
    public DateTimeOffset? LastUpdated => DateTimeOffset.TryParse(meta.Get(CachedAtKey), out var value) ? value : null;

    public async Task<IReadOnlyList<BranchInfo>> GetAllAsync()
    {
        if (branches is not null)
        {
            return branches;
        }

        try
        {
            if (meta.Get(CacheKey) is { Length: > 2 } cached &&
                JsonSerializer.Deserialize<List<BranchInfo>>(cached, Options) is { Count: > 0 } fromCouchbase)
            {
                return branches = fromCouchbase;
            }
        }
        catch (Exception)
        {
            // A damaged copy is replaced from the packaged file below.
        }

        await using var stream = await FileSystem.Current.OpenAppPackageFileAsync("branches.json");
        branches = await JsonSerializer.DeserializeAsync<List<BranchInfo>>(stream, Options) ?? [];
        try
        {
            meta.Set(CacheKey, JsonSerializer.Serialize(branches, Options));
            meta.Set(CachedAtKey, DateTimeOffset.Now.ToString("O"));
        }
        catch (Exception)
        {
            // The list still works from memory.
        }

        return branches;
    }

    /// <summary>Straight-line distance in metres (Location.CalculateDistance works in kilometres).</summary>
    public static double DistanceMetres(GeoPoint from, GeoPoint to) =>
        Location.CalculateDistance(from.Latitude, from.Longitude, to.Latitude, to.Longitude, DistanceUnits.Kilometers) * 1000;
}
