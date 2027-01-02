using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// One shipment, its scan history and its counter intake. Opened by route: shipment-details?trackingNumber=...
/// Only the ID travels (decision D6): the shipment is always reloaded from the API, so the page never shows stale
/// data after an edit, a status change or an intake. The page switches between "Overview" and "Scan history".
/// </summary>
public sealed partial class ShipmentDetailsViewModel(AppServices services) : ViewModelBase(services), IQueryAttributable
{
    public const string OverviewSection = "Overview";
    public const string ScansSection = "Scans";

    public ObservableCollection<ScanEntry> Scans { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    public partial string TrackingNumber { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShipment))]
    [NotifyCanExecuteChangedFor(nameof(EditCommand), nameof(ReceiveCommand), nameof(ShowLabelCommand))]
    public partial Shipment? Shipment { get; private set; }

    /// <summary>OF2: how old the shown data is, also when it came from the cache.</summary>
    [ObservableProperty]
    public partial string LastUpdatedText { get; private set; } = string.Empty;

    public bool HasShipment => Shipment is not null;

    public string Title => string.IsNullOrEmpty(TrackingNumber) ? "Shipment" : TrackingNumber;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverviewSelected), nameof(IsScansSelected))]
    public partial string SelectedSection { get; set; } = OverviewSection;

    public bool IsOverviewSelected => SelectedSection == OverviewSection;

    public bool IsScansSelected => SelectedSection == ScansSection;

    public string ScanCountText => Scans.Count == 1 ? "1 scan" : $"{Scans.Count} scans";

    /// <summary>The latest counter intake for this parcel (kept on the device, UC2).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIntake))]
    public partial IntakeRecord? Intake { get; private set; }

    public bool HasIntake => Intake is not null;

    /// <summary>shipment-details?trackingNumber=APX-12345678</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (Routes.ReadString(query, Routes.Query.TrackingNumber) is { } trackingNumber)
        {
            TrackingNumber = trackingNumber.ToUpperInvariant();
        }
    }

    /// <summary>Page Appearing (EventToCommandBehavior): reload every time, also after coming back from edit or intake.</summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task AppearingAsync()
    {
        if (string.IsNullOrEmpty(TrackingNumber))
        {
            return;
        }

        await LoadAsync();
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var current = Data.GetShipmentAsync(TrackingNumber);
            var history = Data.GetScansAsync(TrackingNumber);
            await Task.WhenAll(current, history);

            Shipment = await current;
            LastUpdatedText = Shipment.RefreshedAt is { } refreshed
                ? $"{(Services.Network.IsOnline ? string.Empty : "Offline · saved on this phone · ")}Last updated {refreshed.LocalDateTime:dd MMM HH:mm}"
                : string.Empty;
            Scans.Clear();
            foreach (var scan in await history)
            {
                Scans.Add(scan);
            }

            OnPropertyChanged(nameof(ScanCountText));
        });

        Intake = await Services.Intake.GetLatestForAsync(TrackingNumber);
    }

    [RelayCommand]
    private void ShowSection(string? section) => SelectedSection = section ?? OverviewSection;

    [RelayCommand(CanExecute = nameof(HasShipment))]
    private Task EditAsync() =>
        GoToAsync($"{Routes.ShipmentEdit}?{Routes.Query.TrackingNumber}={Routes.Encode(TrackingNumber)}");

    [RelayCommand(CanExecute = nameof(HasShipment))]
    private Task ReceiveAsync() =>
        GoToAsync($"{Routes.Intake}?{Routes.Query.TrackingNumber}={Routes.Encode(TrackingNumber)}");

    [RelayCommand(CanExecute = nameof(HasShipment))]
    private Task ShowLabelAsync() =>
        GoToAsync($"{Routes.Label}?{Routes.Query.TrackingNumber}={Routes.Encode(TrackingNumber)}");
}
