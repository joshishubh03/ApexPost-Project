using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Shipments list: search, status filter chips and paging, all done by the API (page, pageSize, status, city).
/// The API has no free-text search, so the search box takes either a full tracking number (opens that shipment)
/// or a city (exact match, the API's city filter). Selecting a row opens shipment-details?trackingNumber=...
/// </summary>
public sealed partial class ShipmentsViewModel : ViewModelBase
{
    private const int PageSize = 20;

    private string? appliedCity;
    private StatusChip selectedChip;
    private int page = 1;
    private int totalPages;
    private int totalCount;

    public ShipmentsViewModel(AppServices services)
        : base(services)
    {
        StatusChips = new ObservableCollection<StatusChip>(
            new[] { new StatusChip("All", null) }
                .Concat(ShipmentStatusInfo.All.Select(status => new StatusChip(ShipmentStatusInfo.ToDisplayText(status), status))));
        selectedChip = StatusChips[0];
        selectedChip.IsSelected = true;

        Data.ShipmentsChanged += (_, _) => LoadCommand.Execute(null);
        LoadCommand.Execute(null);
    }

    public ObservableCollection<Shipment> Shipments { get; } = [];

    public ObservableCollection<StatusChip> StatusChips { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearSearchCommand))]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    public partial Shipment? SelectedShipment { get; set; }

    [ObservableProperty]
    public partial string EmptyText { get; private set; } = "No shipments match these filters.";

    public string PageText => totalPages == 0
        ? "No results"
        : $"Page {page} of {totalPages} · {totalCount} shipment{(totalCount == 1 ? string.Empty : "s")}";

    public string FilterText => appliedCity is null ? "All cities" : $"City: {appliedCity}";

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task LoadAsync() => RunAsync(async () =>
    {
        var result = await Data.GetShipmentsAsync(new ShipmentQuery
        {
            Page = page,
            PageSize = PageSize,
            Status = selectedChip.Status,
            City = appliedCity
        });

        // A refresh after a delete can leave the current page past the end: go back to the last page.
        if (result.Items.Count == 0 && page > 1 && result.TotalPages > 0)
        {
            page = result.TotalPages;
            result = await Data.GetShipmentsAsync(new ShipmentQuery { Page = page, PageSize = PageSize, Status = selectedChip.Status, City = appliedCity });
        }

        Shipments.Clear();
        foreach (var shipment in result.Items)
        {
            Shipments.Add(shipment);
        }

        SetPaging(result.Page, result.TotalPages, result.TotalCount);
        EmptyText = appliedCity is null ? "No shipments match these filters." : $"No shipments for city \"{appliedCity}\".";
    });

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        await LoadAsync();
        IsRefreshing = false;
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task SearchAsync()
    {
        var text = SearchText.Trim();
        if (TrackingNumbers.Normalize(text) is { } trackingNumber)
        {
            // A full tracking number: the details page loads it (404 → "Shipment not found").
            await OpenTrackingNumberAsync(trackingNumber);
            return;
        }

        appliedCity = text.Length == 0 ? null : text;
        page = 1;
        OnPropertyChanged(nameof(FilterText));
        ClearSearchCommand.NotifyCanExecuteChanged();
        await LoadAsync();
    }

    private bool CanClearSearch() => !string.IsNullOrEmpty(SearchText) || appliedCity is not null;

    [RelayCommand(CanExecute = nameof(CanClearSearch))]
    private async Task ClearSearchAsync()
    {
        SearchText = string.Empty;
        appliedCity = null;
        page = 1;
        OnPropertyChanged(nameof(FilterText));
        ClearSearchCommand.NotifyCanExecuteChanged();
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SelectChipAsync(StatusChip? chip)
    {
        if (chip is null || ReferenceEquals(chip, selectedChip))
        {
            return;
        }

        selectedChip.IsSelected = false;
        selectedChip = chip;
        chip.IsSelected = true;
        page = 1;
        await LoadAsync();
    }

    private bool CanGoNext() => page < totalPages;

    private bool CanGoPrevious() => page > 1;

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private Task NextPageAsync()
    {
        page++;
        return LoadAsync();
    }

    [RelayCommand(CanExecute = nameof(CanGoPrevious))]
    private Task PreviousPageAsync()
    {
        page--;
        return LoadAsync();
    }

    /// <summary>Route with a simple query parameter: shipment-details?trackingNumber=APX-12345678.</summary>
    [RelayCommand]
    private async Task OpenShipmentAsync(Shipment? shipment)
    {
        if (shipment is null)
        {
            return;
        }

        SelectedShipment = null; // so the same row can be tapped again later
        await OpenTrackingNumberAsync(shipment.TrackingNumber);
    }

    [RelayCommand]
    private Task NewShipmentAsync() => GoToAsync($"//{Routes.NewShipment}");

    private Task OpenTrackingNumberAsync(string trackingNumber) =>
        GoToAsync($"{Routes.ShipmentDetails}?{Routes.Query.TrackingNumber}={Routes.Encode(trackingNumber)}");

    private void SetPaging(int currentPage, int pages, int count)
    {
        page = currentPage;
        totalPages = pages;
        totalCount = count;
        OnPropertyChanged(nameof(PageText));
        NextPageCommand.NotifyCanExecuteChanged();
        PreviousPageCommand.NotifyCanExecuteChanged();
    }
}
