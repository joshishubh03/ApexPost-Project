using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace ApexPost.Admin.Services;

/// <summary>Claims stored in the admin's (encrypted, HttpOnly) session cookie.</summary>
public static class AdminClaims
{
    public const string AdminRole = "Admin";

    /// <summary>The API JWT. It stays on the server side of the cookie and is never rendered into a page.</summary>
    public const string AccessToken = "access_token";

    public const string ExpiresAt = "expires_at";

    public static ClaimsPrincipal CreatePrincipal(TokenResponse token)
    {
        ArgumentNullException.ThrowIfNull(token);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, token.UserName),
            new(ClaimTypes.Name, token.UserName),
            new(AccessToken, token.AccessToken),
            new(ExpiresAt, token.ExpiresAtUtc.ToString("O", CultureInfo.InvariantCulture))
        };
        claims.AddRange(token.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        return new ClaimsPrincipal(new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme,
            ClaimTypes.Name,
            ClaimTypes.Role));
    }
}
