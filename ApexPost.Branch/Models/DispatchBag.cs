namespace ApexPost.Branch.Models;

/// <summary>One parcel in a dispatch bag (UC3).</summary>
public sealed class BagItem
{
    public string TrackingNumber { get; init; } = string.Empty;

    public string City { get; init; } = string.Empty;

    public decimal WeightKg { get; init; }

    public DateTime ScannedAtLocal { get; init; }
}

/// <summary>
/// A closed dispatch bag. The bag page passes this whole object to the summary page through
/// ShellNavigationQueryParameters (decision D6: the summary shows exactly what was scanned, so nothing is reloaded).
/// </summary>
public sealed class DispatchBag
{
    public string BagNumber { get; init; } = string.Empty;

    public IReadOnlyList<BagItem> Items { get; init; } = [];

    public DateTime StartedAtLocal { get; init; }

    public DateTime ClosedAtLocal { get; init; }

    public int Limit { get; init; }

    public int DuplicatesRejected { get; init; }

    public int UnknownRejected { get; init; }

    public int ItemCount => Items.Count;

    public decimal TotalWeightKg => Items.Sum(item => item.WeightKg);

    public TimeSpan Duration => ClosedAtLocal - StartedAtLocal;
}

/// <summary>The answer when a tracking number is offered to the open bag.</summary>
public enum BagAddOutcome
{
    Added,
    Duplicate,
    Unknown,
    Full,
    InvalidFormat,
    Error
}

public sealed record BagAddResult(BagAddOutcome Outcome, string Message, BagItem? Item = null)
{
    public bool IsAdded => Outcome == BagAddOutcome.Added;
}
