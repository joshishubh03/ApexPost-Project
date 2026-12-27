using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Summary of a closed bag. It receives the DispatchBag object itself (ShellNavigationQueryParameters, used once and
/// then cleared by Shell), so it shows exactly what was scanned without asking the API again.
/// </summary>
public sealed partial class BagSummaryViewModel(AppServices services) : ViewModelBase(services), IQueryAttributable
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBag))]
    public partial DispatchBag? Bag { get; private set; }

    public bool HasBag => Bag is not null;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(Routes.Query.Bag, out var value) && value is DispatchBag bag)
        {
            Bag = bag;
        }
    }

    /// <summary>"../dispatch-bag" replaces the summary with a new, empty bag.</summary>
    [RelayCommand]
    private Task NewBagAsync() => GoToAsync($"../{Routes.DispatchBag}");

    [RelayCommand]
    private Task DoneAsync() => GoToAsync("..");
}
