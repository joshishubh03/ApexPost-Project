using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;
using ApexPost.Branch.Views;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Shipments list: search, status filter chips and paging, all done by the API (page, pageSize, status, city).
/// The API has no free-text search, so the search box takes either a full tracking number (opens that shipment)
/// or a city (exact match, the API's city filter). Selecting a row opens the details page.
/// </summary>
public sealed partial class ShipmentsViewModel : ViewModelBase
{
    private const int PageSize = 20;

    private string searchText = string.Empty;
    private string? appliedCity;
    private StatusChip selectedChip;
    private int page = 1;
    private int totalPages;
    private int totalCount;
    private bool isRefreshing;
    private Shipment? selectedShipment;
    private string emptyText = "No shipments match these filters.";

    public ShipmentsViewModel(AppServices services)
        : base(services)
    {
        StatusChips = new ObservableCollection<StatusChip>(
            new[] { new StatusChip("All", null) }
                .Concat(ShipmentStatusInfo.All.Select(status => new StatusChip(ShipmentStatusInfo.ToDisplayText(status), status))));
        selectedChip = StatusChips[0];
        selectedChip.IsSelected = true;

        LoadCommand = new AsyncRelayCommand(LoadAsync);
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        SearchCommand = new AsyncRelayCommand(SearchAsync);
        ClearSearchCommand = new AsyncRelayCommand(ClearSearchAsync, () => !string.IsNullOrEmpty(SearchText) || appliedCity is not null);
        SelectChipCommand = new AsyncRelayCommand(SelectChipAsync);
        NextPageCommand = new AsyncRelayCommand(() => GoToPageAsync(page + 1), () => page < totalPages);
        PreviousPageCommand = new AsyncRelayCommand(() => GoToPageAsync(page - 1), () => page > 1);
        OpenShipmentCommand = new AsyncRelayCommand(OpenShipmentAsync);
        NewShipmentCommand = new AsyncRelayCommand(() => Shell.Current.GoToAsync("//newshipment"));

        Data.ShipmentsChanged += (_, _) => LoadCommand.Execute(null);
        LoadCommand.Execute(null);
    }

    public ObservableCollection<Shipment> Shipments { get; } = [];

    public ObservableCollection<StatusChip> StatusChips { get; }

    public AsyncRelayCommand LoadCommand { get; }

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand SearchCommand { get; }

    public AsyncRelayCommand ClearSearchCommand { get; }

    public AsyncRelayCommand SelectChipCommand { get; }

    public AsyncRelayCommand NextPageCommand { get; }

    public AsyncRelayCommand PreviousPageCommand { get; }

    public AsyncRelayCommand OpenShipmentCommand { get; }

    public AsyncRelayCommand NewShipmentCommand { get; }

    public string SearchText
    {
        get => searchText;
        set
        {
            if (SetProperty(ref searchText, value ?? string.Empty))
            {
                ClearSearchCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool IsRefreshing { get => isRefreshing; set => SetProperty(ref isRefreshing, value); }

    public Shipment? SelectedShipment { get => selectedShipment; set => SetProperty(ref selectedShipment, value); }

    public string EmptyText { get => emptyText; private set => SetProperty(ref emptyText, value); }

    public string PageText => totalPages == 0
        ? "No results"
        : $"Page {page} of {totalPages} · {totalCount} shipment{(totalCount == 1 ? string.Empty : "s")}";

    public string FilterText => appliedCity is null ? "All cities" : $"City: {appliedCity}";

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

    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        await LoadAsync();
        IsRefreshing = false;
    }

    private async Task SearchAsync()
    {
        var text = SearchText.Trim();
        if (TrackingNumberPattern().IsMatch(text))
        {
            // A full tracking number: open it directly (404 → "Shipment not found").
            Shipment? found = null;
            await RunAsync(async () => found = await Data.GetShipmentAsync(text.ToUpperInvariant()));
            if (found is not null)
            {
                await OpenShipmentAsync(found);
            }

            return;
        }

        appliedCity = text.Length == 0 ? null : text;
        page = 1;
        OnPropertyChanged(nameof(FilterText));
        ClearSearchCommand.NotifyCanExecuteChanged();
        await LoadAsync();
    }

    private async Task ClearSearchAsync()
    {
        SearchText = string.Empty;
        appliedCity = null;
        page = 1;
        OnPropertyChanged(nameof(FilterText));
        ClearSearchCommand.NotifyCanExecuteChanged();
        await LoadAsync();
    }

    private async Task SelectChipAsync(object? parameter)
    {
        if (parameter is not StatusChip chip || ReferenceEquals(chip, selectedChip))
        {
            return;
        }

        selectedChip.IsSelected = false;
        selectedChip = chip;
        chip.IsSelected = true;
        page = 1;
        await LoadAsync();
    }

    private async Task GoToPageAsync(int newPage)
    {
        page = newPage;
        await LoadAsync();
    }

    /// <summary>Stack navigation: the selected shipment goes to the details page through its constructor.</summary>
    private async Task OpenShipmentAsync(object? parameter)
    {
        if (parameter is not Shipment shipment)
        {
            return;
        }

        SelectedShipment = null; // so the same row can be tapped again later
        await Shell.Current.Navigation.PushAsync(new ShipmentDetailsPage(new ShipmentDetailsViewModel(Services, shipment)));
    }

    private void SetPaging(int currentPage, int pages, int count)
    {
        page = currentPage;
        totalPages = pages;
        totalCount = count;
        OnPropertyChanged(nameof(PageText));
        NextPageCommand.NotifyCanExecuteChanged();
        PreviousPageCommand.NotifyCanExecuteChanged();
    }

    [GeneratedRegex(@"^APX-\d{8}$", RegexOptions.IgnoreCase)]
    private static partial Regex TrackingNumberPattern();
}
