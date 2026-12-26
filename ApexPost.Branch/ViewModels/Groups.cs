using ApexPost.Branch.Models;

namespace ApexPost.Branch.ViewModels;

/// <summary>Dispatch bag items grouped by destination city (grouped CollectionView).</summary>
public sealed class BagCityGroup(string city, IEnumerable<BagItem> items) : List<BagItem>(items)
{
    public string City { get; } = city;

    public string Header => $"{City} ({Count})";
}

/// <summary>CSV preview rows grouped into "Valid" and "Invalid" (grouped CollectionView).</summary>
public sealed class CsvRowGroup(string name, IEnumerable<CsvRowItem> rows) : List<CsvRowItem>(rows)
{
    public string Name { get; } = name;

    public string Header => $"{Name} ({Count})";
}

/// <summary>One line of the end-of-day summary: a condition and how many parcels had it.</summary>
public sealed record ConditionCount(ParcelCondition Condition, int Count);
