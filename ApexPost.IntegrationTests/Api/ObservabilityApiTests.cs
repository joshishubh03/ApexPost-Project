using System.Net;

namespace ApexPost.Api.Tests;

/// <summary>Week 6 A5: every API response carries a correlation ID, and error bodies carry the W3C trace ID.</summary>
[Collection(ApiCollection.Name)]
public sealed class ObservabilityApiTests(ApiTestHost host)
{
    private const string CorrelationHeader = "X-Correlation-ID";

    [Fact]
    public async Task Every_response_returns_a_correlation_id()
    {
        using var client = host.CreateAnonymousClient();

        using var response = await client.GetAsync($"{ApiRoutes.ShipmentsV2}?pageSize=1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(Assert.Single(response.Headers.GetValues(CorrelationHeader))));
    }

    [Fact]
    public async Task A_caller_supplied_correlation_id_is_echoed()
    {
        var supplied = Guid.NewGuid().ToString("D");
        using var client = host.CreateAuthenticatedClient();
        client.DefaultRequestHeaders.Add(CorrelationHeader, supplied);

        using var response = await client.GetAsync($"{ApiRoutes.ShipmentsV2}?pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(supplied, Assert.Single(response.Headers.GetValues(CorrelationHeader)));
    }

    [Fact]
    public async Task An_incoming_traceparent_is_continued_and_returned_in_problem_details()
    {
        const string traceId = "4bf92f3577b34da6a3ce929d0e0e4736";
        using var client = host.CreateAnonymousClient();
        client.DefaultRequestHeaders.Add("traceparent", $"00-{traceId}-00f067aa0ba902b7-01");

        using var response = await client.GetAsync($"{ApiRoutes.ShipmentsV2}?pageSize=1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(traceId, body, StringComparison.Ordinal);
    }
}
