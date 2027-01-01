using System.Reflection;
using System.Text.Json;
using ApexPost.Courier.Models;

namespace ApexPost.Courier.Services;

/// <summary>Loads today's deliveries from the JSON file embedded in the app (no API or login, as in the legacy app).</summary>
public sealed class DeliveryStore : IDeliveryStore
{
    private const string ResourceName = "ApexPost.Courier.Data.deliveries.json";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<Delivery>> LoadTodayAsync(CancellationToken cancellationToken = default)
    {
        // Same short pause as the legacy app, so the refresh spinner is visible.
        await Task.Delay(800, cancellationToken);

        await using var stream = typeof(DeliveryStore).GetTypeInfo().Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing.");
        return await JsonSerializer.DeserializeAsync<List<Delivery>>(stream, JsonOptions, cancellationToken) ?? [];
    }
}
