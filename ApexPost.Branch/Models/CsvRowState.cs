namespace ApexPost.Branch.Models;

/// <summary>Where a CSV row is in the import (UC5). Shown as a colour through CsvRowStateToColorConverter.</summary>
public enum CsvRowState
{
    /// <summary>Failed the checks on the device; never sent.</summary>
    Invalid,

    /// <summary>Passed the checks; waiting to be sent.</summary>
    Ready,

    Importing,

    /// <summary>201 from the API.</summary>
    Created,

    /// <summary>Saved on this phone while offline; the outbox sends it later.</summary>
    Queued,

    /// <summary>400 from the API (its field errors are shown on the row).</summary>
    Rejected,

    /// <summary>409 from the API: the tracking number already exists.</summary>
    Conflict,

    /// <summary>Network or server failure.</summary>
    Failed,

    /// <summary>Not sent: the import was cancelled or stopped at an error.</summary>
    Skipped
}
