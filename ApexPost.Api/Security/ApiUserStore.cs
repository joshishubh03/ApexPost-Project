using Microsoft.AspNetCore.Identity;

namespace ApexPost.Api.Security;

/// <summary>
/// One API user (Week 6 B1). Users are configuration, not data: "Auth:Users" in User Secrets / the deployment secret
/// store. Only a PBKDF2 hash of the password is stored (ASP.NET Core Identity's PasswordHasher, V3 format), never the
/// password itself. Create a hash with: dotnet run --project ApexPost.Api -- hash-password "&lt;password&gt;"
/// </summary>
public sealed class ApiUser
{
    public string UserName { get; init; } = string.Empty;
    public string PasswordHash { get; init; } = string.Empty;
    public string[] Roles { get; init; } = [];
    public string? CourierId { get; init; }
}

/// <summary>Checks a user name and password against the configured users.</summary>
public sealed class ApiUserStore
{
    public const string SectionName = "Auth:Users";

    private static readonly PasswordHasher<ApiUser> Hasher = new();

    // Verifying against this hash when the user does not exist keeps the response time the same, so the endpoint
    // does not reveal which user names exist.
    private static readonly string DummyHash = Hasher.HashPassword(new ApiUser(), Guid.NewGuid().ToString("N"));

    private readonly Dictionary<string, ApiUser> users;

    public ApiUserStore(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        users = (configuration.GetSection(SectionName).Get<ApiUser[]>() ?? [])
            .Where(user => !string.IsNullOrWhiteSpace(user.UserName) && !string.IsNullOrWhiteSpace(user.PasswordHash))
            .ToDictionary(user => user.UserName.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    public int Count => users.Count;

    /// <summary>The user, or null when the name is unknown or the password is wrong (same answer for both).</summary>
    public ApiUser? Validate(string? userName, string? password)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
        {
            return null;
        }

        if (!users.TryGetValue(userName.Trim(), out var user))
        {
            Hasher.VerifyHashedPassword(new ApiUser(), DummyHash, password);
            return null;
        }

        return Hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed
            ? null
            : user;
    }

    /// <summary>PBKDF2 hash for the "hash-password" command (used to fill Auth:Users:N:PasswordHash).</summary>
    public static string HashPassword(string password) => Hasher.HashPassword(new ApiUser(), password);
}
