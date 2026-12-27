using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// UC3 dispatch bag. "Scan parcels" opens scanner?purpose=bag (continuous scanning into the shared BagService);
/// parcels can also be typed in. The list is grouped by destination city. "Close bag" passes the whole DispatchBag
/// object to the summary with ShellNavigationQueryParameters (decision D6).
/// </summary>
public sealed partial class DispatchBagViewModel : ViewModelBase, IQueryAttributable
{
    public DispatchBagViewModel(AppServices services)
        : base(services)
    {
        services.Bags.Changed += (_, _) => Refresh();
        Refresh();
    }

    public ObservableCollection<BagCityGroup> Groups { get; } = [];

    [ObservableProperty]
    public partial string BagNumber { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial DateTime? StartedAt { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CloseBagCommand))]
    public partial int Count { get; private set; }

    [ObservableProperty]
    public partial int Limit { get; private set; }

    /// <summary>Count / limit, shown as a warning colour through BagFillToColorConverter.</summary>
    [ObservableProperty]
    public partial double Fill { get; private set; }

    [ObservableProperty]
    public partial int DuplicatesRejected { get; private set; }

    [ObservableProperty]
    public partial int UnknownRejected { get; private set; }

    [ObservableProperty]
    public partial string? LastMessage { get; private set; }

    [ObservableProperty]
    public partial bool LastWasRejected { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddManualCommand))]
    public partial string ManualText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddManualCommand))]
    public partial bool IsManualValid { get; set; }

    /// <summary>The scanner returns here with { scannedCount = n }.</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(Routes.Query.ScannedCount, out var value) && value is int count)
        {
            LastWasRejected = false;
            LastMessage = count == 1 ? "1 parcel in the bag." : $"{count} parcels in the bag.";
        }
    }

    [RelayCommand]
    private void Appearing() => Refresh();

    [RelayCommand]
    private Task ScanAsync() => GoToAsync($"{Routes.Scanner}?{Routes.Query.Purpose}={ScanPurpose.Bag}");

    private bool CanAddManual() => IsManualValid || TrackingNumbers.IsValid(ManualText);

    [RelayCommand(CanExecute = nameof(CanAddManual), AllowConcurrentExecutions = false)]
    private async Task AddManualAsync()
    {
        var value = ManualText;
        ManualText = string.Empty;
        BagAddResult? result = null;
        await RunAsync(async () => result = await Services.Bags.TryAddAsync(value));
        if (result is null)
        {
            return;
        }

        LastWasRejected = !result.IsAdded;
        LastMessage = result.Message;
        if (result.IsAdded)
        {
            Services.Feedback.Accepted();
        }
        else
        {
            Services.Feedback.Rejected();
        }
    }

    [RelayCommand]
    private void Remove(BagItem? item)
    {
        if (item is not null)
        {
            Services.Bags.Remove(item.TrackingNumber);
        }
    }

    private bool CanClose() => Count > 0;

    /// <summary>Complex object between ViewModels: "../bag-summary" replaces this page, carrying the DispatchBag.</summary>
    [RelayCommand(CanExecute = nameof(CanClose), AllowConcurrentExecutions = false)]
    private async Task CloseBagAsync()
    {
        var confirmed = await Shell.Current.DisplayAlertAsync("Close bag", $"Close {BagNumber} with {Count} parcels?", "Close bag", "Keep scanning");
        if (!confirmed)
        {
            return;
        }

        var bag = Services.Bags.Close();
        await GoToAsync($"../{Routes.BagSummary}", new ShellNavigationQueryParameters { [Routes.Query.Bag] = bag });
    }

    private void Refresh()
    {
        var bags = Services.Bags;
        BagNumber = string.IsNullOrEmpty(bags.BagNumber) ? "New bag" : bags.BagNumber;
        StartedAt = bags.StartedAtLocal;
        Count = bags.Count;
        Limit = bags.Limit;
        Fill = Limit == 0 ? 0 : (double)Count / Limit;
        DuplicatesRejected = bags.DuplicatesRejected;
        UnknownRejected = bags.UnknownRejected;

        Groups.Clear();
        foreach (var group in bags.Items.GroupBy(item => item.City).OrderBy(group => group.Key))
        {
            Groups.Add(new BagCityGroup(group.Key, group.OrderBy(item => item.ScannedAtLocal)));
        }
    }
}
