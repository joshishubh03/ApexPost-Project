using ApexPost.Branch.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Branch.ViewModels;

/// <summary>One status filter chip on the shipments list. Status null means "All".</summary>
public sealed partial class StatusChip(string label, ShipmentStatus? status) : ObservableObject
{
    public string Label { get; } = label;

    public ShipmentStatus? Status { get; } = status;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
