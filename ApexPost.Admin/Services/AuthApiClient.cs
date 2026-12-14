using System.Net;
using System.Net.Http.Json;

namespace ApexPost.Admin.Services;

/// <summary>Answer of the API's POST /api/auth/token.</summary>
public sealed record TokenResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAtUtc, string UserName, string[] Roles);

/// <summary>Result of a sign-in attempt, with a message that is safe to show to the user.</summary>
public sealed record SignInResult(TokenResponse? Token, string? Error)
{
    public bool Succeeded => Token is not null;

    public static SignInResult Success(TokenResponse token) => new(token, null);

    public static SignInResult Fail(string error) => new(null, error);
}

/// <summary>
/// Calls the API sign-in endpoint. It is not part of the partner OpenAPI contract, so it is not in the generated
/// client; this small wrapper uses the same named HttpClient.
/// </summary>
public sealed class AuthApiClient(IHttpClientFactory httpClientFactory)
{
    public const string TokenPath = "api/auth/token";

    public async Task<SignInResult> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        var http = httpClientFactory.CreateClient(AdminApi.HttpClientName);
        try
        {
            using var response = await http.PostAsJsonAsync(TokenPath, new { userName, password }, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
                return token is null || string.IsNullOrWhiteSpace(token.AccessToken)
                    ? SignInResult.Fail("The API returned an empty sign-in response.")
                    : SignInResult.Success(token);
            }

            var problem = ApiProblem.FromResponse((int)response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
            return SignInResult.Fail(response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "The user name or password is incorrect.",
                HttpStatusCode.TooManyRequests => "Too many sign-in attempts. Wait a minute and try again.",
                HttpStatusCode.BadRequest => "Enter a user name and a password.",
                _ => problem.UserMessage
            });
        }
        catch (HttpRequestException)
        {
            return SignInResult.Fail(ApiProblem.UnreachableMessage);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SignInResult.Fail(ApiProblem.UnreachableMessage);
        }
    }
}
