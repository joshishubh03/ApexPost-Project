using System.Collections.Concurrent;

namespace ApexPost.Api.DebugDemo;

/// <summary>
/// WEEK 6 A4 DEMO (branch week6-debug-demo only, never merged). FIXED version of the leaky audit cache from
/// DEBUGGING-LOG.md, investigation 3: an instance field of a singleton (no static root) holding at most
/// <see cref="Capacity"/> batches; the oldest is dropped when a new one arrives, so memory stays flat.
/// </summary>
public sealed class ScanBatchAuditCache
{
    public const int Capacity = 500;

    private readonly ConcurrentQueue<ScanBatchRecord> batches = new();

    public int Count => batches.Count;

    public Guid Remember(int scanCount)
    {
        var record = new ScanBatchRecord(Guid.NewGuid(), DateTimeOffset.UtcNow, scanCount, new byte[64 * 1024]);
        batches.Enqueue(record);
        while (batches.Count > Capacity && batches.TryDequeue(out _))
        {
            // Drop the oldest batches until the cache is back at its capacity.
        }

        return record.BatchId;
    }
}

/// <summary>One remembered batch (demo only).</summary>
public sealed record ScanBatchRecord(Guid BatchId, DateTimeOffset ReceivedAtUtc, int ScanCount, byte[] RawPayload);
