using System.Collections.Concurrent;

namespace ApexPost.Api.DebugDemo;

/// <summary>
/// WEEK 6 A4 DEMO (branch week6-debug-demo only, never merged). DELIBERATELY LEAKY, to practise memory dump analysis
/// (DEBUGGING-LOG.md, investigation 3). It "remembers" every uploaded scan batch for auditing in a static dictionary
/// that nothing ever removes from, so the API's memory grows with every request until the process is restarted.
/// </summary>
public sealed class ScanBatchAuditCache
{
    private static readonly ConcurrentDictionary<Guid, ScanBatchRecord> Batches = new();

    public int Count => Batches.Count;

    public Guid Remember(int scanCount)
    {
        // The raw payload is kept "for auditing": 64 KB per batch makes the growth easy to see.
        var record = new ScanBatchRecord(Guid.NewGuid(), DateTimeOffset.UtcNow, scanCount, new byte[64 * 1024]);
        Batches[record.BatchId] = record;
        return record.BatchId;
    }
}

/// <summary>One remembered batch (demo only).</summary>
public sealed record ScanBatchRecord(Guid BatchId, DateTimeOffset ReceivedAtUtc, int ScanCount, byte[] RawPayload);
