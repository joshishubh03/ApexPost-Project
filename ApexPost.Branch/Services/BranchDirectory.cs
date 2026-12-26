using System.Text.Json;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>Reads the branch list shipped with the app (Resources/Raw/branches.json) once (UC6).</summary>
public sealed class BranchDirectory
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    private IReadOnlyList<BranchInfo>? branches;

    public async Task<IReadOnlyList<BranchInfo>> GetAllAsync()
    {
        if (branches is not null)
        {
            return branches;
        }

        await using var stream = await FileSystem.Current.OpenAppPackageFileAsync("branches.json");
        branches = await JsonSerializer.DeserializeAsync<List<BranchInfo>>(stream, Options) ?? [];
        return branches;
    }

    /// <summary>Straight-line distance in metres (Location.CalculateDistance works in kilometres).</summary>
    public static double DistanceMetres(GeoPoint from, GeoPoint to) =>
        Location.CalculateDistance(from.Latitude, from.Longitude, to.Latitude, to.Longitude, DistanceUnits.Kilometers) * 1000;
}
