namespace ApexPost.Branch.Models;

/// <summary>Shipment statuses, with the same names as the API.</summary>
public enum ShipmentStatus
{
    Created,
    PickedUp,
    InTransit,
    OutForDelivery,
    Delivered,
    Failed
}

/// <summary>Display texts for statuses (no rules: the API decides which changes are allowed).</summary>
public static class ShipmentStatusInfo
{
    public static IReadOnlyList<ShipmentStatus> All { get; } = Enum.GetValues<ShipmentStatus>();

    public static string ToDisplayText(ShipmentStatus status) => status switch
    {
        ShipmentStatus.Created => "Created",
        ShipmentStatus.PickedUp => "Picked up",
        ShipmentStatus.InTransit => "In transit",
        ShipmentStatus.OutForDelivery => "Out for delivery",
        ShipmentStatus.Delivered => "Delivered",
        ShipmentStatus.Failed => "Failed",
        _ => status.ToString()
    };
}
