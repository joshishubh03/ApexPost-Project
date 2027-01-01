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
/// Week 10 (OF2, OF3, OF7): offline the page comes from the Couchbase cache with "Last updated"; "Waiting to send (n)"
/// opens the outbox. Both follow Couchbase change listeners that exist only while the page is on screen.
/// </summary>
public sealed partial class ShipmentsViewModel : ViewModelBase
{
    private const int PageSize = 20;

    private string? appliedCity;
    private StatusChip selectedChip;
    private int page = 1;
    private int totalPages;
    private int totalCount;
    private IDisposable? cacheListener;
    private IDisposable? outboxListener;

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

    [ObservableProperty]
    public partial string LastUpdatedText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWaiting))]
    public partial int WaitingCount { get; private set; }

    public bool HasWaiting => WaitingCount > 0;

    public string WaitingText => $"Waiting to send ({WaitingCount})";

    /// <summary>Page Appearing: start the Couchbase change listeners (OF7).</summary>
    public void Start()
    {
        cacheListener ??= Services.Offline.ListenForChanges(RefreshFromCache);
        outboxListener ??= Services.Outbox.Listen(UpdateWaiting);
        UpdateWaiting();
    }

    /// <summary>Page Disappearing: remove the listeners.</summary>
    public void Stop()
    {
        cacheListener?.Dispose();
        cacheListener = null;
        outboxListener?.Dispose();
        outboxListener = null;
    }

    [RelayCommand]
    private Task OpenOutboxAsync() => GoToAsync(Routes.Outbox);

    private void UpdateWaiting()
    {
        WaitingCount = Services.Outbox.WaitingCount;
        OnPropertyChanged(nameof(WaitingText));
    }

    /// <summary>
    /// A cached shipment changed (the sender saved the server's answer, or a local change): update the rows on screen
    /// from Couchbase, without calling the API (so a refresh never triggers another refresh).
    /// </summary>
    private void RefreshFromCache()
    {
        if (!Services.Network.IsOnline)
        {
            var page = Services.Offline.GetCachedShipments(CurrentQuery());
            ShowPage(page);
            return;
        }

        var cached = Services.Offline.GetCachedShipments(new ShipmentQuery { Page = 1, PageSize = 1000 }).Items
            .ToDictionary(shipment => shipment.TrackingNumber, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < Shipments.Count; i++)
        {
            if (cached.TryGetValue(Shipments[i].TrackingNumber, out var fresh) &&
                (fresh.Status != Shipments[i].Status || fresh.IsPendingSync != Shipments[i].IsPendingSync))
            {
                Shipments[i] = fresh;
            }
        }
    }

    private ShipmentQuery CurrentQuery() => new() { Page = page, PageSize = PageSize, Status = selectedChip.Status, City = appliedCity };

    private void ShowPage(ShipmentPage result)
    {
        Shipments.Clear();
        foreach (var shipment in result.Items)
        {
            Shipments.Add(shipment);
        }

        SetPaging(result.Page, result.TotalPages, result.TotalCount);
        LastUpdatedText = result.LastUpdated is { } updated
            ? $"{(result.FromCache ? "Offline · saved on this phone · " : string.Empty)}Last updated {updated.LocalDateTime:dd MMM HH:mm}"
            : result.FromCache ? "Offline · nothing saved on this phone yet" : string.Empty;
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task LoadAsync() => RunAsync(async () =>
    {
        // OF2: Couchbase first, so the list is never empty while the API answers (or when it can't).
        if (Shipments.Count == 0)
        {
            ShowPage(Services.Offline.GetCachedShipments(CurrentQuery()));
        }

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

        ShowPage(result);
        UpdateWaiting();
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
