using System.ComponentModel;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views.Details;

namespace ApexPost.Branch.Views;

/// <summary>
/// Content switching (as in StudentHub stage 2): the ViewModel says which section is selected; this purely visual
/// code puts the matching ContentView into the content host. Both views share the page's BindingContext.
/// </summary>
public partial class ShipmentDetailsPage : ContentPage
{
    private readonly ShipmentDetailsViewModel viewModel;
    private readonly ShipmentOverviewView overview = new();
    private readonly ScanHistoryView scanHistory = new();

    public ShipmentDetailsPage(ShipmentDetailsViewModel viewModel)
    {
        InitializeComponent();
        this.viewModel = viewModel;
        BindingContext = viewModel;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        ShowSection();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShipmentDetailsViewModel.SelectedSection))
        {
            ShowSection();
        }
    }

    private void ShowSection() =>
        SectionHost.Content = viewModel.IsScansSelected ? scanHistory : overview;
}
