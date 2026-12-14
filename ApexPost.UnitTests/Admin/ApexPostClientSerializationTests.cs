using System.Net;
using System.Text;
using ApexPost.Client;

namespace ApexPost.UnitTests.Admin;

/// <summary>
/// Regression tests for the Week 6 admin-panel bug: the API answered 200/201 but the NSwag client threw
/// "Could not deserialize the response" because the API writes enums as strings and the client expected numbers.
/// </summary>
public sealed class ApexPostClientSerializationTests
{
    private const string ShipmentJson = """
        {"trackingNumber":"APX-10000001","status":"InTransit","weightKg":2.5,
         "recipient":{"name":"Jordan Example","phone":"+15550100123","address":"12 Elm Row","city":"Maplewood"},
         "latestScan":{"scanType":"Pickup","location":"Maplewood Depot","scannedAtUtc":"2026-12-12T10:00:00+00:00"},
         "createdAtUtc":"2026-12-12T09:00:00+00:00","updatedAtUtc":"2026-12-12T10:00:00+00:00"}
        """;

    [Fact]
    public async Task A_shipment_with_string_enums_is_read()
    {
        var client = CreateClient(HttpStatusCode.OK, ShipmentJson, out _);

        var shipment = await client.GetShipmentAsync("APX-10000001");

        Assert.Equal(CourierShipmentStatus.InTransit, shipment.Status);
        Assert.Equal(CourierScanType.Pickup, shipment.LatestScan?.ScanType);
        Assert.Equal(2.5m, shipment.WeightKg);
    }

    [Fact]
    public async Task A_page_of_shipments_is_read()
    {
        var page = $$"""{"items":[{{ShipmentJson}}],"page":1,"pageSize":20,"totalCount":1,"totalPages":1}""";
        var client = CreateClient(HttpStatusCode.OK, page, out _);

        var result = await client.ListShipmentsAsync(1, 20, null, null);

        Assert.Equal(CourierShipmentStatus.InTransit, Assert.Single(result.Items).Status);
    }

    [Fact]
    public async Task A_status_change_is_sent_as_a_string()
    {
        var client = CreateClient(HttpStatusCode.OK, ShipmentJson, out var handler);

        await client.UpdateShipmentStatusAsync("APX-10000001", new UpdateStatusRequest { Status = CourierShipmentStatus.OutForDelivery });

        Assert.Contains("\"status\":\"OutForDelivery\"", handler.LastRequestBody, StringComparison.Ordinal);
    }

    private static ApexPostApiClient CreateClient(HttpStatusCode status, string body, out RecordingHandler handler)
    {
        handler = new RecordingHandler(status, body);
        return new ApexPostApiClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test/") });
    }

    private sealed class RecordingHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string LastRequestBody { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Content is not null)
            {
                LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
