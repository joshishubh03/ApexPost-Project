using ApexPost.Courier.Models;

namespace ApexPost.Courier.Navigation;

/// <summary>
/// Legacy view models called <c>Application.Current.MainPage.Navigation.PushAsync/PopAsync</c>. They now ask this
/// service, so they never touch pages or the Shell directly.
/// </summary>
public interface INavigationService
{
    Task OpenDeliveryAsync(Delivery delivery);

    Task GoBackAsync();
}

public sealed class ShellNavigationService : INavigationService
{
    public Task OpenDeliveryAsync(Delivery delivery) =>
        Shell.Current.GoToAsync(Routes.DeliveryDetails, new ShellNavigationQueryParameters
        {
            [Routes.DeliveryParameter] = delivery
        });

    public Task GoBackAsync() => Shell.Current.GoToAsync("..");
}
