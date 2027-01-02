using ApexPost.Branch.Models;

namespace ApexPost.BranchTests;

public sealed class OpenedNotificationTests
{
    private readonly OutboxFixture fixture = new(_ => throw new NotSupportedException());

    [Fact]
    public void Two_messages_without_text_are_two_entries_with_their_own_shipment()
    {
        fixture.Notifications.AddOpened(null, null, "APX-10000001", "message-1");
        fixture.Notifications.AddOpened(null, null, "apx-10000002", "message-2");

        var all = fixture.Notifications.GetAll();
        Assert.Equal(["APX-10000001", "APX-10000002"], all.Select(item => item.TrackingNumber).Order());
        Assert.All(all, item => Assert.True(item.IsRead && item.Title.Contains(item.TrackingNumber!, StringComparison.Ordinal)));
    }

    [Fact]
    public void Opening_the_same_message_again_adds_nothing()
    {
        fixture.Notifications.AddOpened(null, null, "APX-10000001", "message-1");
        fixture.Notifications.AddOpened(null, null, "APX-10000001", "message-1");

        Assert.Single(fixture.Notifications.GetAll());
    }

    [Fact]
    public void A_message_listed_on_arrival_is_marked_read_when_opened()
    {
        fixture.Notifications.Add("Ready", "At the counter", NotificationSource.Firebase, "APX-10000001");

        fixture.Notifications.AddOpened("Ready", "At the counter", "APX-10000001", null);

        Assert.True(Assert.Single(fixture.Notifications.GetAll()).IsRead);
    }

    [Fact]
    public void The_same_text_for_another_shipment_is_a_new_entry()
    {
        fixture.Notifications.Add("Ready", "At the counter", NotificationSource.Firebase, "APX-10000001");

        fixture.Notifications.AddOpened("Ready", "At the counter", "APX-10000002", null);

        Assert.Equal(2, fixture.Notifications.GetAll().Count);
    }
}
