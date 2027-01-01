using CommunityToolkit.Mvvm.Messaging.Messages;

namespace ApexPost.Courier.Messages;

/// <summary>
/// Replaces <c>MessagingCenter.Send(this, Messages.DeliveryCompleted, trackingNumber)</c>: the details page tells the
/// list that a delivery was completed. Sent and received through <see cref="CommunityToolkit.Mvvm.Messaging.IMessenger"/>.
/// </summary>
public sealed class DeliveryCompletedMessage(string trackingNumber) : ValueChangedMessage<string>(trackingNumber);
