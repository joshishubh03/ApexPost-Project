using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ApexPost.Api.Security;

/// <summary>Body of POST /api/auth/token.</summary>
public sealed class TokenRequest
{
    [Required, StringLength(100)]
    public string UserName { get; init; } = string.Empty;

    [Required, StringLength(200)]
    public string Password { get; init; } = string.Empty;
}

/// <summary>Answer of POST /api/auth/token.</summary>
public sealed record TokenResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAtUtc, string UserName, IReadOnlyList<string> Roles);

/// <summary>
/// Week 6 B1: sign-in for the admin panel (and any other first-party client). Exchanges a user name and password for a
/// short-lived JWT signed with the same key the API validates. Rate-limited per client IP; failures always return the
/// same 401 so user names cannot be probed. Kept out of the partner OpenAPI contract on purpose.
/// </summary>
public static class AuthEndpoints
{
    public const string Route = "/api/auth/token";
    public const string LoginRateLimitPolicy = "login";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapPost(Route, IssueToken)
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimitPolicy)
            .DisableAntiforgery()
            .ExcludeFromDescription();

        return endpoints;
    }

    internal static Results<Ok<TokenResponse>, ProblemHttpResult, ValidationProblem> IssueToken(
        TokenRequest? request,
        ApiUserStore users,
        DevelopmentTokenIssuer issuer,
        IConfiguration configuration,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("ApexPost.Api.Auth");

        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors, title: "The sign-in request is not valid.");
        }

        var user = users.Validate(request!.UserName, request.Password);
        if (user is null)
        {
            // The user name is logged, the password never is (and the masking enricher would hide it anyway).
            logger.LogWarning("Failed sign-in for {UserName}", request.UserName.Trim());
            return TypedResults.Problem(
                "The user name or password is incorrect.",
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Sign-in failed.");
        }

        var lifetime = TimeSpan.FromMinutes(configuration.GetValue("Auth:AccessTokenMinutes", 30));
        var token = issuer.Issue(user.Roles, user.CourierId, lifetime, subject: user.UserName);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Issued an access token for {UserName} valid until {ExpiresAtUtc}", user.UserName, token.ExpiresAtUtc);
        }

        return TypedResults.Ok(new TokenResponse(token.AccessToken, token.TokenType, token.ExpiresAtUtc, user.UserName, user.Roles));
    }

    private static Dictionary<string, string[]> Validate(TokenRequest? request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request is null)
        {
            errors["body"] = ["A JSON body with userName and password is required."];
            return errors;
        }

        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        foreach (var result in results)
        {
            foreach (var member in result.MemberNames.DefaultIfEmpty(string.Empty))
            {
                var key = string.IsNullOrEmpty(member) ? "body" : char.ToLowerInvariant(member[0]) + member[1..];
                errors[key] = [result.ErrorMessage ?? "Invalid value."];
            }
        }

        return errors;
    }
}
