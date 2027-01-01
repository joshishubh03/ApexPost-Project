using ApexPost.Courier.Models;

namespace ApexPost.Courier.Services;

/// <summary>Today's deliveries. Legacy: a static DeliveryStore class; now an injected service.</summary>
public interface IDeliveryStore
{
    Task<IReadOnlyList<Delivery>> LoadTodayAsync(CancellationToken cancellationToken = default);
}
