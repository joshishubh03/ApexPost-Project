using System.Net.Http.Headers;
using ApexPost.Client;
using Microsoft.AspNetCore.Components.Authorization;

namespace ApexPost.Admin.Services;

/// <summary>
/// Creates the Week 4 NSwag client (<see cref="ApexPostApiClient"/>) with the signed-in admin's bearer token. Scoped,
/// so inside an interactive circuit it reads that circuit's user. The admin panel has no other way to reach data.
/// </summary>
public sealed class AdminApi(IHttpClientFactory httpClientFactory, AuthenticationStateProvider authenticationStateProvider)
{
    public const string HttpClientName = "ApexPostApi";

    public async Task<IApexPostApiClient> CreateClientAsync()
    {
        var state = await authenticationStateProvider.GetAuthenticationStateAsync();
        var token = state.User.FindFirst(AdminClaims.AccessToken)?.Value;

        var http = httpClientFactory.CreateClient(HttpClientName);
        if (!string.IsNullOrWhiteSpace(token))
        {
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return new ApexPostApiClient(http);
    }
}
