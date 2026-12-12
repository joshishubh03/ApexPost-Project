using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ApexPost.Api.Security;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ApexPost.Api.Tests;

/// <summary>Week 6 B1: POST /api/auth/token, the sign-in the admin panel uses.</summary>
[Collection(ApiCollection.Name)]
public sealed class AuthApiTests(ApiTestHost host)
{
    [Fact]
    public async Task Valid_admin_credentials_return_a_token_that_the_api_accepts()
    {
        using var client = host.CreateAnonymousClient();

        using var response = await client.PostAsJsonAsync(AuthEndpoints.Route,
            new { userName = ApiTestHost.AdminUserName, password = ApiTestHost.AdminPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(token);
        Assert.Equal("Bearer", token.TokenType);
        Assert.Contains("Admin", token.Roles);
        Assert.True(token.ExpiresAtUtc > DateTimeOffset.UtcNow);

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token.AccessToken);
        Assert.Equal(ApiTestHost.AdminUserName, jwt.Subject);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var list = await client.GetAsync($"{ApiRoutes.ShipmentsV2}?pageSize=1");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
    }

    [Theory]
    [InlineData(ApiTestHost.AdminUserName, "wrong-password")]
    [InlineData("no.such.user", ApiTestHost.AdminPassword)]
    public async Task Wrong_password_and_unknown_user_get_the_same_401(string userName, string password)
    {
        using var client = host.CreateAnonymousClient();

        using var response = await client.PostAsJsonAsync(AuthEndpoints.Route, new { userName, password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("The user name or password is incorrect.", body.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Missing_fields_are_a_400_validation_problem()
    {
        using var client = host.CreateAnonymousClient();

        using var response = await client.PostAsJsonAsync(AuthEndpoints.Route, new { userName = "", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = body.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("userName", out _));
        Assert.True(errors.TryGetProperty("password", out _));
    }

    [Fact]
    public async Task A_courier_token_cannot_use_admin_operations()
    {
        using var client = host.CreateAnonymousClient();
        using var login = await client.PostAsJsonAsync(AuthEndpoints.Route,
            new { userName = "courier-007", password = ApiTestHost.AdminPassword });
        var token = await login.Content.ReadFromJsonAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);

        using var delete = await client.DeleteAsync($"{ApiRoutes.ShipmentsV2}/{ApiTestHost.NewTrackingNumber()}");

        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }
}
