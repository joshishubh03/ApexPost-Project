using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;

namespace ApexPost.BranchTests;

public sealed class OutboxSenderTests
{
    private const string Number = "APX-10000001";

    private static readonly SendResult NoConnection = new(SendOutcome.RetryLater, "No connection");
    private static readonly SendResult Sent = new(SendOutcome.Sent, "Sent");

    [Fact]
    public async Task A_newer_entry_never_overtakes_an_older_one_that_waits_for_its_next_try()
    {
        var fixture = new OutboxFixture(_ => NoConnection);
        fixture.Queue(OutboxOperation.CreateShipment, Number);
        fixture.Online = true;
        await fixture.Sender.SendPendingAsync("test");
        fixture.Api.Answer = _ => Sent;

        // The create now waits 2 s. Adding an entry starts the sender.
        fixture.Queue(OutboxOperation.ChangeStatus, Number);
        await fixture.Sender.SendPendingAsync("test");
        Assert.Single(fixture.Api.Requests);

        await fixture.Sender.SendPendingAsync("test", ignoreWait: true);
        Assert.Equal(
            [OutboxOperation.CreateShipment, OutboxOperation.CreateShipment, OutboxOperation.ChangeStatus],
            fixture.Api.Requests.Select(request => request.Operation));
        Assert.Empty(fixture.Outbox.GetAll());
    }

    [Fact]
    public async Task Signing_in_again_sends_at_once_even_when_an_entry_still_waits()
    {
        var fixture = new OutboxFixture(_ => NoConnection);
        fixture.Queue(OutboxOperation.CreateShipment, Number);
        fixture.Online = true;
        await fixture.Sender.SendPendingAsync("test");
        fixture.Api.Answer = _ => Sent;

        fixture.Sender.Resume();

        Assert.Empty(fixture.Outbox.GetAll());
    }

    [Fact]
    public async Task A_trigger_during_a_send_is_not_lost_and_never_runs_a_second_send_at_the_same_time()
    {
        var fixture = new OutboxFixture(_ => Sent);
        var release = new TaskCompletionSource();
        var running = 0;
        var mostAtOnce = 0;
        fixture.Api.BeforeAnswer = async () =>
        {
            mostAtOnce = Math.Max(mostAtOnce, Interlocked.Increment(ref running));
            await release.Task;
            Interlocked.Decrement(ref running);
        };
        fixture.Queue(OutboxOperation.CreateShipment, Number);
        fixture.Online = true;
        var first = fixture.Sender.SendPendingAsync("test");

        fixture.Queue(OutboxOperation.CreateShipment, "APX-10000002");
        Assert.Equal(0, await fixture.Sender.SendPendingAsync("second"));
        release.SetResult();
        await first;

        Assert.Empty(fixture.Outbox.GetAll());
        Assert.Equal(2, fixture.Api.Requests.Count);
        Assert.Equal(1, mostAtOnce);
    }

    [Fact]
    public async Task A_401_pauses_sending_and_does_not_count_as_an_attempt()
    {
        var fixture = new OutboxFixture(_ => new SendResult(SendOutcome.Unauthorized, "Session expired"));
        fixture.Queue(OutboxOperation.CreateShipment, Number);
        fixture.Online = true;

        await fixture.Sender.SendPendingAsync("test");
        await fixture.Sender.SendPendingAsync("test", ignoreWait: true);

        Assert.True(fixture.Sender.IsPaused);
        Assert.Single(fixture.Api.Requests);
        var entry = Assert.Single(fixture.Outbox.GetAll());
        Assert.Equal(0, entry.Attempts);
        Assert.Equal(OutboxState.Waiting, entry.State);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    [InlineData(9, 300)]
    [InlineData(50, 300)]
    public void The_wait_doubles_up_to_five_minutes(int attempts, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), OutboxSender.WaitFor(attempts));
}
