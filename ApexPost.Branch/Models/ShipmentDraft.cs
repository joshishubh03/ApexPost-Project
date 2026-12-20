namespace ApexPost.Branch.Models;

/// <summary>The values of the create / edit form. WeightKg is null when the text is not a number (the API answers 400).</summary>
public sealed class ShipmentDraft
{
    public string TrackingNumber { get; init; } = string.Empty;

    public decimal? WeightKg { get; init; }

    public string RecipientName { get; init; } = string.Empty;

    public string RecipientPhone { get; init; } = string.Empty;

    public string RecipientAddress { get; init; } = string.Empty;

    public string City { get; init; } = string.Empty;
}
