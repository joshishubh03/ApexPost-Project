namespace ApexPost.Branch.Models;

/// <summary>One ApexPost branch from Resources/Raw/branches.json (UC6).</summary>
public sealed class BranchInfo
{
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string City { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string Hours { get; set; } = string.Empty;

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    public GeoPoint Point => new(Latitude, Longitude);
}

/// <summary>A branch and its distance from the current position, in metres (shown through DistanceToTextConverter).</summary>
public sealed class BranchDistance(BranchInfo branch, double? distanceMetres)
{
    public BranchInfo Branch { get; } = branch;

    public double? DistanceMetres { get; } = distanceMetres;

    public bool HasDistance => DistanceMetres is not null;
}
