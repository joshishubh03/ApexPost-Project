using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;
using ApexPost.Branch.Views;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// One shipment and its scan history. The page switches between two ContentViews ("Overview" and "Scan history")
/// in a content host; this ViewModel only says which one is selected.
/// </summary>
public sealed class ShipmentDetailsViewModel : ViewModelBase
{
    public const string OverviewSection = "Overview";
    public const string ScansSection = "Scans";

    private Shipment shipment;
    private string selectedSection = OverviewSection;

    public ShipmentDetailsViewModel(AppServices services, Shipment shipment)
        : base(services)
    {
        this.shipment = shipment;
        LoadCommand = new AsyncRelayCommand(LoadAsync);
        ShowSectionCommand = new RelayCommand(parameter => SelectedSection = parameter as string ?? OverviewSection);
        EditCommand = new AsyncRelayCommand(EditAsync);
        LoadCommand.Execute(null);
    }

    public ObservableCollection<ScanEntry> Scans { get; } = [];

    public AsyncRelayCommand LoadCommand { get; }

    public RelayCommand ShowSectionCommand { get; }

    public AsyncRelayCommand EditCommand { get; }

    public Shipment Shipment { get => shipment; private set => SetProperty(ref shipment, value); }

    public string Title => shipment.TrackingNumber;

    public string SelectedSection
    {
        get => selectedSection;
        set
        {
            if (SetProperty(ref selectedSection, value))
            {
                OnPropertyChanged(nameof(IsOverviewSelected));
                OnPropertyChanged(nameof(IsScansSelected));
            }
        }
    }

    public bool IsOverviewSelected => SelectedSection == OverviewSection;

    public bool IsScansSelected => SelectedSection == ScansSection;

    public string ScanCountText => Scans.Count == 1 ? "1 scan" : $"{Scans.Count} scans";

    /// <summary>Reloads the shipment and its scans from the data service (404 → "Shipment not found").</summary>
    private Task LoadAsync() => RunAsync(async () =>
    {
        var current = Data.GetShipmentAsync(shipment.TrackingNumber);
        var history = Data.GetScansAsync(shipment.TrackingNumber);
        await Task.WhenAll(current, history);

        Shipment = await current;
        Scans.Clear();
        foreach (var scan in await history)
        {
            Scans.Add(scan);
        }

        OnPropertyChanged(nameof(ScanCountText));
    });

    /// <summary>Stack navigation: the edit page gets the shipment through its constructor.</summary>
    private Task EditAsync() =>
        Shell.Current.Navigation.PushAsync(new ShipmentEditPage(new ShipmentEditViewModel(Services, Shipment)));
}
