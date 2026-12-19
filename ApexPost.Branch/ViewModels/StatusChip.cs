using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;

namespace ApexPost.Branch.ViewModels;

/// <summary>One status filter chip on the shipments list. Status null means "All".</summary>
public sealed class StatusChip(string label, ShipmentStatus? status) : ObservableObject
{
    private bool isSelected;

    public string Label { get; } = label;

    public ShipmentStatus? Status { get; } = status;

    public bool IsSelected { get => isSelected; set => SetProperty(ref isSelected, value); }
}
