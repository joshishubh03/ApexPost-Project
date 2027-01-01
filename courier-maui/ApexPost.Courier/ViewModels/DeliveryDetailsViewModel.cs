using ApexPost.Courier.Messages;
using ApexPost.Courier.Models;
using ApexPost.Courier.Navigation;
using ApexPost.Courier.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace ApexPost.Courier.ViewModels;

/// <summary>
/// One delivery. Legacy: created with <c>new DeliveryDetailsViewModel(delivery)</c> in the page's code-behind, with
/// DependencyService for the toast and the file share. Now created by DI; the delivery arrives as a Shell navigation
/// parameter (<see cref="IQueryAttributable"/>).
/// </summary>
public sealed partial class DeliveryDetailsViewModel(
    IToastService toast,
    IFileShareService fileShare,
    IMessenger messenger,
    INavigationService navigation) : ObservableObject, IQueryAttributable
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMarkDelivered))]
    [NotifyCanExecuteChangedFor(nameof(MarkDeliveredCommand))]
    public partial Delivery? Delivery { get; set; }

    public bool CanMarkDelivered => Delivery is { IsDelivered: false };

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(Routes.DeliveryParameter, out var value) && value is Delivery delivery)
        {
            Delivery = delivery;
        }
    }

    [RelayCommand(CanExecute = nameof(CanMarkDelivered))]
    private async Task MarkDeliveredAsync()
    {
        if (Delivery is null)
        {
            return;
        }

        Delivery.Status = Delivery.DeliveredStatus;
        OnPropertyChanged(nameof(CanMarkDelivered));
        MarkDeliveredCommand.NotifyCanExecuteChanged();

        // Replaces MessagingCenter.Send: the list updates its header (the row itself observes Status).
        messenger.Send(new DeliveryCompletedMessage(Delivery.TrackingNumber));
        toast.Show($"{Delivery.TrackingNumber} marked as delivered");

        await navigation.GoBackAsync();
    }

    [RelayCommand]
    private async Task ShareAsync()
    {
        if (Delivery is null)
        {
            return;
        }

        var summary =
            $"Tracking number: {Delivery.TrackingNumber}\n" +
            $"Recipient: {Delivery.RecipientName}\n" +
            $"Address: {Delivery.Address}, {Delivery.City}\n" +
            $"Status: {Delivery.Status}\n";

        await fileShare.ShareTextFileAsync($"{Delivery.TrackingNumber}.txt", summary);
    }
}
