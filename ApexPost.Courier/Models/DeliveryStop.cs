namespace ApexPost.Courier.Models;

/// <summary>
/// One parcel on the courier's run sheet for the day. A plain model: it holds data and knows nothing about the UI.
/// (The ApexPost version of the lab's Student model: Name becomes TrackingNumber, Course becomes City.)
/// </summary>
public sealed class DeliveryStop
{
    public int Id { get; init; }

    public string TrackingNumber { get; init; } = string.Empty;

    public string City { get; init; } = string.Empty;
}
