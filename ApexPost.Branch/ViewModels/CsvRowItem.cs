using ApexPost.Branch.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Branch.ViewModels;

/// <summary>One CSV row on the preview; its state and message change while it is imported.</summary>
public sealed partial class CsvRowItem : ObservableObject
{
    public int LineNumber { get; init; }

    public string TrackingNumber { get; init; } = string.Empty;

    public string Summary { get; init; } = string.Empty;

    public ShipmentDraft? Draft { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateText))]
    public partial CsvRowState State { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; set; }

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    public string StateText => State switch
    {
        CsvRowState.Invalid => "Invalid",
        CsvRowState.Ready => "Ready",
        CsvRowState.Importing => "Sending…",
        CsvRowState.Created => "Created",
        CsvRowState.Queued => "Waiting to send",
        CsvRowState.Rejected => "400 Rejected",
        CsvRowState.Conflict => "409 Exists",
        CsvRowState.Failed => "Failed",
        _ => "Skipped"
    };
}
