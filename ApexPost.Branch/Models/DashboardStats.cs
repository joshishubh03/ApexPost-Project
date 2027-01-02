namespace ApexPost.Branch.Models;

/// <summary>The four numbers on the dashboard.</summary>
public sealed class DashboardStats
{
    public int CreatedToday { get; init; }

    public int InTransit { get; init; }

    public int Delivered { get; init; }

    public int Failed { get; init; }

    /// <summary>Week 10: counted from the Couchbase cache because the API could not be reached.</summary>
    public bool FromCache { get; init; }
}
