using ApexPost.Api.DebugDemo;

namespace ApexPost.UnitTests.DebugDemo;

/// <summary>
/// WEEK 6 A4 DEMO (branch week6-debug-demo only): regression tests for investigation 3. The leaky version kept every
/// batch in a static dictionary, so a second instance (as after a restart of the DI container in tests) still saw them
/// and the count only ever grew.
/// </summary>
public sealed class ScanBatchAuditCacheTests
{
    [Fact]
    public void The_cache_never_holds_more_than_its_capacity()
    {
        var cache = new ScanBatchAuditCache();

        for (var i = 0; i < ScanBatchAuditCache.Capacity * 3; i++)
        {
            cache.Remember(scanCount: 10);
        }

        Assert.Equal(ScanBatchAuditCache.Capacity, cache.Count);
    }

    [Fact]
    public void Each_cache_instance_owns_its_batches()
    {
        var first = new ScanBatchAuditCache();
        first.Remember(scanCount: 5);

        var second = new ScanBatchAuditCache();

        Assert.Equal(0, second.Count);
    }
}
