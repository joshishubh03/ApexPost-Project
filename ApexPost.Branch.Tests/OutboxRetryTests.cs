using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;

namespace ApexPost.BranchTests;

public sealed class OutboxRetryTests
{
    private const string Number = "APX-10000001";

    [Fact]
    public async Task Send_mine_again_uses_a_new_key_and_the_servers_version_so_the_api_does_not_replay_the_conflict()
    {
        var server = new Shipment { TrackingNumber = Number, Status = ShipmentStatus.PickedUp, Version = "v2" };
        var fixture = new OutboxFixture(entry => entry.ExpectedVersion == "v2"
            ? new SendResult(SendOutcome.Sent, "Sent", Shipment.CopyOf(server, status: ShipmentStatus.InTransit))
            : new SendResult(SendOutcome.Conflict, "Changed on the server", server));
        fixture.Queue(OutboxOperation.ChangeStatus, Number, "v1");
        fixture.Online = true;
        await fixture.Sender.SendPendingAsync("test");
        var conflict = Assert.Single(fixture.Outbox.GetAll());
        Assert.Equal(OutboxState.Conflict, conflict.State);

        fixture.Outbox.Retry(conflict, "v2");
        await fixture.Sender.SendPendingAsync("test");

        Assert.Empty(fixture.Outbox.GetAll());
        Assert.Equal(2, fixture.Api.Requests.Count);
        Assert.NotEqual(fixture.Api.Requests[0].Key, fixture.Api.Requests[1].Key);
        Assert.Equal("v2", fixture.Api.Requests[1].IfMatch);
    }

    [Fact]
    public async Task Try_again_after_a_rejection_uses_a_new_key_and_keeps_the_place_in_the_queue()
    {
        var fixture = new OutboxFixture(_ => new SendResult(SendOutcome.Rejected, "HTTP 404"));
        fixture.Queue(OutboxOperation.ChangeStatus, Number);
        fixture.Online = true;
        await fixture.Sender.SendPendingAsync("test");
        var failed = Assert.Single(fixture.Outbox.GetAll());
        fixture.Online = false;

        var retried = fixture.Outbox.Retry(failed);

        var only = Assert.Single(fixture.Outbox.GetAll());
        Assert.Equal(retried.Id, only.Id);
        Assert.NotEqual(failed.Id, only.Id);
        Assert.Equal(failed.CreatedAt, only.CreatedAt);
        Assert.Equal(failed.Payload, only.Payload);
        Assert.Equal(OutboxState.Waiting, only.State);
        Assert.Equal(0, only.Attempts);
    }

    [Fact]
    public async Task An_automatic_retry_after_a_lost_answer_keeps_the_same_key()
    {
        var fixture = new OutboxFixture(_ => new SendResult(SendOutcome.RetryLater, "No connection"));
        fixture.Queue(OutboxOperation.CreateShipment, Number);
        fixture.Online = true;
        await fixture.Sender.SendPendingAsync("test");
        fixture.Api.Answer = _ => new SendResult(SendOutcome.Sent, "Sent");

        await fixture.Sender.SendPendingAsync("test", ignoreWait: true);

        Assert.Empty(fixture.Outbox.GetAll());
        Assert.Equal(fixture.Api.Requests[0].Key, fixture.Api.Requests[1].Key);
    }
}
