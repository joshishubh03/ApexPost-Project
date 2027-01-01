using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;
using ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>
/// Week 10 (OF4-OF6): sends one outbox entry. These calls are made with the HttpClient directly (the typed client has
/// no way to add per-request headers), with:
/// <list type="bullet">
/// <item>Idempotency-Key: the entry id, so a resend after a lost answer is not stored twice (OF5);</item>
/// <item>X-Device-Id: the device id from SecureStorage (SC3);</item>
/// <item>If-Match: for a status change, the row version the phone last saw (OF6).</item>
/// </list>
/// The answer is reduced to a <see cref="SendResult"/>; the body of an error is read only for its title and the
/// server's current shipment, and no header value is ever written to a message.
/// </summary>
public sealed partial class ApiShipmentDataService
{
    private const string ShipmentsPath = "api/v2/shipments";
    private const string IntakesPath = "api/intakes";

    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<SendResult> SendAsync(OutboxEntry entry, string deviceId, CancellationToken cancellationToken)
    {
        using var request = entry.Operation switch
        {
            OutboxOperation.CreateShipment => new HttpRequestMessage(HttpMethod.Post, ShipmentsPath),
            OutboxOperation.ChangeStatus => new HttpRequestMessage(HttpMethod.Patch, $"{ShipmentsPath}/{Uri.EscapeDataString(entry.TrackingNumber)}/status"),
            _ => new HttpRequestMessage(HttpMethod.Post, IntakesPath)
        };
        request.Content = new StringContent(entry.Payload, Encoding.UTF8, "application/json");
        request.Headers.Add("Idempotency-Key", entry.Id);
        request.Headers.Add("X-Device-Id", deviceId);
        if (entry.Operation == OutboxOperation.ChangeStatus && !string.IsNullOrEmpty(entry.ExpectedVersion))
        {
            request.Headers.TryAddWithoutValidation("If-Match", $"\"{entry.ExpectedVersion}\"");
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return new SendResult(SendOutcome.RetryLater, "No connection to the server.");
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            var body = await response.Content.ReadAsStringAsync(CancellationToken.None);
            if (response.IsSuccessStatusCode)
            {
                return new SendResult(SendOutcome.Sent, "Sent", ReadShipment(body), status);
            }

            var problem = ProblemBody.Parse(body);
            var reason = problem.FieldErrors is { Count: > 0 } errors
                ? string.Join(" ", errors.SelectMany(pair => pair.Value))
                : problem.Detail ?? problem.Title ?? $"HTTP {status}";

            switch (response.StatusCode)
            {
                case HttpStatusCode.Unauthorized:
                    return new SendResult(SendOutcome.Unauthorized, "Session expired", null, status);
                case HttpStatusCode.Conflict:
                    var current = ReadCurrentShipment(body);
                    // A 409 without the server's shipment and with Retry-After means "this key is still being processed".
                    if (current is null && response.Headers.RetryAfter?.Delta is { } wait && entry.Operation != OutboxOperation.CreateShipment)
                    {
                        return new SendResult(SendOutcome.RetryLater, "Still being processed", null, status, wait);
                    }

                    return new SendResult(SendOutcome.Conflict, reason, current, status);
                case HttpStatusCode.TooManyRequests:
                    return new SendResult(SendOutcome.RetryLater, "Too many requests", null, status, response.Headers.RetryAfter?.Delta);
                case HttpStatusCode.BadRequest or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity:
                    return new SendResult(SendOutcome.Rejected, $"{reason} (HTTP {status})", null, status);
                default:
                    return new SendResult(SendOutcome.RetryLater, $"Server error (HTTP {status})", null, status);
            }
        }
    }

    private static Shipment? ReadShipment(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("trackingNumber", out _) && document.RootElement.TryGetProperty("recipient", out _)
                ? ToModel(document.RootElement.Deserialize<ShipmentResponseV2>(WireOptions)!)
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>The 409 ProblemDetails carries the server's current shipment in its "current" extension.</summary>
    private static Shipment? ReadCurrentShipment(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("current", out var current) && current.ValueKind == JsonValueKind.Object
                ? ToModel(current.Deserialize<ShipmentResponseV2>(WireOptions)!)
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
