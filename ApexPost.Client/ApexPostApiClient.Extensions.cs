namespace ApexPost.Client;

/// <summary>
/// Hand-written additions to the NSwag-generated <see cref="ApexPostApiClient"/>. The generated file is never edited;
/// this partial class adds convenience members on top of it.
/// </summary>
public partial class ApexPostApiClient
{
    public const int NotFoundStatusCode = 404;

    /// <summary>
    /// The API writes enums as strings ("InTransit"), but the NSwag System.Text.Json output adds no enum converter,
    /// so every response containing a status failed to deserialize (found in Week 6 with the admin panel; see
    /// DEBUGGING-LOG.md). Hooks into the generated partial method, so the generated file stays untouched.
    /// </summary>
    static partial void UpdateJsonSerializerSettings(System.Text.Json.JsonSerializerOptions settings) =>
        settings.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());

    /// <summary>Gets a shipment, or null when the API answers 404 Not Found.</summary>
    public async Task<ShipmentResponseV2?> TryGetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        try
        {
            return await GetShipmentAsync(trackingNumber, cancellationToken).ConfigureAwait(false);
        }
        catch (ApexPostApiException exception) when (exception.StatusCode == NotFoundStatusCode)
        {
            return null;
        }
    }
}
