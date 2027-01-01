using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Courier.Models;

/// <summary>
/// One delivery from Data/deliveries.json. Legacy: Newtonsoft [JsonProperty] attributes and a plain class, so the list
/// had to replace the item to show a new status. Now System.Text.Json (web defaults read the camelCase names) and
/// an observable <see cref="Status"/>, so the row updates by itself.
/// </summary>
public sealed partial class Delivery : ObservableObject
{
    public const string DeliveredStatus = "Delivered";

    public string TrackingNumber { get; set; } = string.Empty;

    public string RecipientName { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string City { get; set; } = string.Empty;

    public double WeightKg { get; set; }

    public DateTime DueBy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDelivered))]
    public partial string Status { get; set; } = string.Empty;

    [JsonIgnore]
    public bool IsDelivered => Status == DeliveredStatus;
}
