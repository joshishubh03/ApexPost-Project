using System.Net.Http.Headers;

namespace ApexPost.Branch.Security;

/// <summary>
/// Week 10 (SecureDeviceHub AuthTokenHandler pattern): adds "Authorization: Bearer" from <see cref="TokenStorageService"/>
/// to every request of the app's one HttpClient, typed-client calls and outbox sends alike. The token is never written
/// to a log or an error message.
/// </summary>
public sealed class AuthTokenHandler(TokenStorageService tokens) : DelegatingHandler(new HttpClientHandler())
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Headers.Authorization is null && tokens.AccessToken is { Length: > 0 } token)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
