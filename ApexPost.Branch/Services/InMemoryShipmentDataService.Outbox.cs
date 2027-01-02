using System.Text.Json;
using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;

namespace ApexPost.Branch.Services;

/// <summary>
/// Week 10: the sample-data build (-p:BranchSampleData=true) sends its outbox to the in-memory data, so the outbox,
/// the sender and the notifications can be tried on a phone without the API. Keys already seen are answered again
/// without a second change, like the API's Idempotency-Key middleware.
/// </summary>
public sealed partial class InMemoryShipmentDataService : IOutboxTransport
{
    private readonly HashSet<string> processedKeys = [];

    public async Task<SendResult> SendAsync(OutboxEntry entry, string deviceId, CancellationToken cancellationToken)
    {
        if (!processedKeys.Add(entry.Id))
        {
            return new SendResult(SendOutcome.Sent, "Replayed");
        }

        try
        {
            using var payload = JsonDocument.Parse(entry.Payload);
            var root = payload.RootElement;
            switch (entry.Operation)
            {
                case OutboxOperation.CreateShipment:
                    var created = await CreateShipmentAsync(new ShipmentDraft
                    {
                        TrackingNumber = root.GetProperty("trackingNumber").GetString() ?? string.Empty,
                        WeightKg = root.TryGetProperty("weightKg", out var weight) && weight.ValueKind == JsonValueKind.Number ? weight.GetDecimal() : null,
                        RecipientName = root.GetProperty("recipientName").GetString() ?? string.Empty,
                        RecipientPhone = root.GetProperty("recipientPhone").GetString() ?? string.Empty,
                        RecipientAddress = root.GetProperty("recipientAddress").GetString() ?? string.Empty,
                        City = root.GetProperty("city").GetString() ?? string.Empty
                    }, cancellationToken);
                    return new SendResult(SendOutcome.Sent, "Sent", created, 201);

                case OutboxOperation.ChangeStatus:
                    var status = Enum.Parse<ShipmentStatus>(root.GetProperty("status").GetString() ?? nameof(ShipmentStatus.Created));
                    var changed = await ChangeStatusAsync(entry.TrackingNumber, status, cancellationToken);
                    return new SendResult(SendOutcome.Sent, "Sent", changed, 200);

                default:
                    await Task.Delay(Latency, cancellationToken);
                    return new SendResult(SendOutcome.Sent, "Sent", null, 201);
            }
        }
        catch (DataServiceException exception) when (exception.Kind is DataErrorKind.Validation or DataErrorKind.NotFound)
        {
            return new SendResult(SendOutcome.Rejected, exception.Message);
        }
        catch (DataServiceException exception) when (exception.Kind == DataErrorKind.Conflict)
        {
            return new SendResult(SendOutcome.Conflict, exception.Message);
        }
    }
}
