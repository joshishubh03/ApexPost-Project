using CommunityToolkit.Mvvm.Messaging.Messages;

namespace ApexPost.Courier.Messages;

/// <summary>
/// Replaces <c>the old message-centre Send call</c>: the details page tells the
/// list that a delivery was completed. Sent and received through <see cref="CommunityToolkit.Mvvm.Messaging.IMessenger"/>.
/// </summary>
public sealed class DeliveryCompletedMessage(string trackingNumber) : ValueChangedMessage<string>(trackingNumber);
