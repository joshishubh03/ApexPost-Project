using ApexPost.Infrastructure.Idempotency;
using ApexPost.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.IntegrationTests.SqlServer;

/// <summary>Week 10 (OF5): an Idempotency-Key runs once, also when copies of the request arrive together.</summary>
[Collection(SqlServerCollection.Name)]
public sealed class IdempotencyStoreTests(SqlServerTestDatabase database)
{
    private readonly SettableClock clock = new();

    private SqlIdempotencyStore CreateStore() =>
        new(new DbContextOptionsBuilder<ApexPostDbContext>().UseSqlServer(database.ConnectionString).Options, clock);

    private static IdempotencyRequest NewRequest() =>
        new(Guid.NewGuid().ToString(), "POST", "/api/v2/shipments", "tester", "device");

    private async Task<int> StartedCountAsync(IdempotencyRequest request)
    {
        var store = CreateStore();
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() => store.TryBeginAsync(request))));
        Assert.All(outcomes, begin => Assert.NotEqual(IdempotencyOutcome.Replay, begin.Outcome));
        return outcomes.Count(begin => begin.Outcome == IdempotencyOutcome.Started);
    }

    [Fact]
    public async Task Only_one_of_many_simultaneous_requests_starts() =>
        Assert.Equal(1, await StartedCountAsync(NewRequest()));

    [Fact]
    public async Task Only_one_request_takes_over_an_abandoned_key()
    {
        // Several keys, because one round does not always make the copies overlap.
        for (var round = 0; round < 25; round++)
        {
            var request = NewRequest();
            await CreateStore().TryBeginAsync(request);
            clock.Now += SqlIdempotencyStore.StaleAfter + TimeSpan.FromSeconds(1);

            Assert.Equal(1, await StartedCountAsync(request));
        }
    }

    [Fact]
    public async Task A_repeat_gets_the_first_answer()
    {
        var request = NewRequest();
        var store = CreateStore();
        await store.TryBeginAsync(request);
        await store.CompleteAsync(request.Key, 201, "application/json", "{\"id\":1}", "/first");

        var repeat = await store.TryBeginAsync(request);

        Assert.Equal(IdempotencyOutcome.Replay, repeat.Outcome);
        Assert.Equal(201, repeat.Stored!.StatusCode);
        Assert.Equal("{\"id\":1}", repeat.Stored.Body);
        Assert.Equal("/first", repeat.Stored.Location);
    }

    private sealed class SettableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 2, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
