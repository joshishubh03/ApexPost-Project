namespace ApexPost.Branch.Models;

/// <summary>One page of shipments, as the API returns it.</summary>
public sealed class ShipmentPage
{
    public IReadOnlyList<Shipment> Items { get; init; } = [];

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public int TotalCount { get; init; }

    public int TotalPages { get; init; }

    /// <summary>Week 10 (OF2): true when the page came from the Couchbase cache (offline or the API unreachable).</summary>
    public bool FromCache { get; init; }

    /// <summary>Week 10 (OF2): when the cache was last refreshed from the API ("Last updated").</summary>
    public DateTimeOffset? LastUpdated { get; init; }
}

/// <summary>What the list asks for: the API's page, pageSize, status and city parameters.</summary>
public sealed class ShipmentQuery
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public ShipmentStatus? Status { get; init; }

    public string? City { get; init; }
}
