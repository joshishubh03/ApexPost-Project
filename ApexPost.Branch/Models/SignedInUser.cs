namespace ApexPost.Branch.Models;

/// <summary>Who is signed in. The token itself stays inside the data service, in memory only.</summary>
public sealed class SignedInUser
{
    public string UserName { get; init; } = string.Empty;

    public IReadOnlyList<string> Roles { get; init; } = [];

    public DateTimeOffset ExpiresAtUtc { get; init; }

    public string RolesText => Roles.Count == 0 ? "No role" : string.Join(", ", Roles);
}
