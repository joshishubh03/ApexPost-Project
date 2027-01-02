using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// UC6 nearest branch. Reads Resources/Raw/branches.json, gets the current location (permission asked now), and sorts
/// the branches by Location.CalculateDistance. Fallback when there is no location (Windows without location, or a
/// refused permission): choose a city and measure from that city's branch instead.
/// </summary>
public sealed partial class BranchFinderViewModel(AppServices services) : ViewModelBase(services)
{
    private IReadOnlyList<BranchInfo> all = [];

    public ObservableCollection<BranchDistance> Branches { get; } = [];

    public ObservableCollection<string> Cities { get; } = [];

    [ObservableProperty]
    public partial GeoPoint? Origin { get; private set; }

    [ObservableProperty]
    public partial string? OriginText { get; private set; }

    /// <summary>OF2: when the branch list was saved on this phone.</summary>
    [ObservableProperty]
    public partial string LastUpdatedText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsLocating { get; private set; }

    [ObservableProperty]
    public partial string? SelectedCity { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial BranchDistance? SelectedBranch { get; set; }

    public bool HasSelection => SelectedBranch is not null;

    partial void OnSelectedCityChanged(string? value)
    {
        var branch = all.FirstOrDefault(item => item.City == value);
        if (branch is not null)
        {
            Origin = branch.Point;
            OriginText = $"Measured from {branch.Name} (chosen city)";
            Sort();
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task AppearingAsync()
    {
        if (all.Count > 0)
        {
            return;
        }

        try
        {
            all = await Services.Branches.GetAllAsync();
        }
        catch (Exception exception)
        {
            ErrorMessage = $"branches.json could not be read: {exception.Message}";
            return;
        }

        LastUpdatedText = Services.Branches.LastUpdated is { } updated
            ? $"Branch list saved on this phone · Last updated {updated.LocalDateTime:dd MMM HH:mm}"
            : string.Empty;

        Cities.Clear();
        foreach (var city in all.Select(branch => branch.City).Distinct().Order())
        {
            Cities.Add(city);
        }

        Sort();
        await FindNearestAsync();
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task FindNearestAsync()
    {
        if (!ApplyPermission(await Services.PermissionGate.RequestLocationAsync(), "Finding the nearest branch"))
        {
            OriginText = "No location. Choose your city below to sort by distance from it.";
            return;
        }

        IsLocating = true;
        OriginText = "Getting your location…";
        try
        {
            var fix = await Services.Location.GetFixAsync();
            if (fix is null)
            {
                OriginText = $"{Services.Location.LastProblem} Choose your city below instead.";
                return;
            }

            Origin = fix.Point;
            OriginText = fix.AccuracyMetres is { } metres ? $"Your location (±{metres:0} m)" : "Your location";
            Sort();
        }
        finally
        {
            IsLocating = false;
        }
    }

    /// <summary>List selection (EventToCommandBehavior on SelectionChanged) shows the branch's details.</summary>
    [RelayCommand]
    private void SelectBranch(BranchDistance? branch) => SelectedBranch = branch;

    [RelayCommand]
    private void CloseDetails() => SelectedBranch = null;

    [RelayCommand]
    private async Task OpenMapAsync()
    {
        if (SelectedBranch is not { } selected)
        {
            return;
        }

        try
        {
            await Map.Default.OpenAsync(selected.Branch.Latitude, selected.Branch.Longitude, new MapLaunchOptions { Name = selected.Branch.Name });
        }
        catch (Exception)
        {
            ErrorMessage = "No maps app is available on this device.";
        }
    }

    private void Sort()
    {
        var origin = Origin;
        var sorted = all
            .Select(branch => new BranchDistance(branch, origin is null ? null : BranchDirectory.DistanceMetres(origin, branch.Point)))
            .OrderBy(item => item.DistanceMetres ?? double.MaxValue)
            .ThenBy(item => item.Branch.Name);

        Branches.Clear();
        foreach (var item in sorted)
        {
            Branches.Add(item);
        }
    }
}
