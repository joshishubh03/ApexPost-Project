using ApexPost.Admin.Services;

namespace ApexPost.UnitTests.Admin;

/// <summary>Week 6 A4 regression tests for investigation 2 (dashboard counts fetched one after another).</summary>
public sealed class ShipmentStatusCounterTests
{
    private enum TestStatus { Created, InTransit, Delivered }

    [Fact]
    public async Task Every_count_is_requested_before_any_of_them_completes()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;

        var counting = ShipmentStatusCounter.CountAllAsync<TestStatus>(async status =>
        {
            Interlocked.Increment(ref started);
            await gate.Task;
            return (int)status * 10;
        });

        // The old foreach loop awaited each call, so only the first one could have started at this point.
        Assert.Equal(Enum.GetValues<TestStatus>().Length, Volatile.Read(ref started));

        gate.SetResult();
        var counts = await counting;

        Assert.NotNull(counts);
        Assert.Equal(0, counts[TestStatus.Created]);
        Assert.Equal(10, counts[TestStatus.InTransit]);
        Assert.Equal(20, counts[TestStatus.Delivered]);
    }

    [Fact]
    public async Task A_failed_count_returns_null_so_the_page_shows_the_error_instead()
    {
        var counts = await ShipmentStatusCounter.CountAllAsync<TestStatus>(status =>
            Task.FromResult<int?>(status == TestStatus.InTransit ? null : 1));

        Assert.Null(counts);
    }
}
