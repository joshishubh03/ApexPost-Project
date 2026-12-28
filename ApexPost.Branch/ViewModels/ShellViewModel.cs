using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>Flyout header, the Week 9 tools menu and Sign out.</summary>
public sealed partial class ShellViewModel(AppServices services) : ViewModelBase(services)
{
    public string UserName => Services.Session.User?.UserName ?? string.Empty;

    public string RolesText => Services.Session.User?.RolesText ?? string.Empty;

    public string SourceName => Data.SourceName;

    [RelayCommand]
    private void SignOut() => Services.Session.End("You have signed out.");

    /// <summary>Flyout menu items push a registered route onto the current page's stack.</summary>
    [RelayCommand]
    private async Task OpenToolAsync(string? route)
    {
        if (string.IsNullOrEmpty(route))
        {
            return;
        }

        // Close the slide-out menu on phones only. On Windows the menu is locked open, and setting
        // FlyoutIsPresented = false there collapses it to a thin rail.
        if (Shell.Current.FlyoutBehavior == FlyoutBehavior.Flyout)
        {
            Shell.Current.FlyoutIsPresented = false;
        }

        await GoToAsync(route);
    }
}
