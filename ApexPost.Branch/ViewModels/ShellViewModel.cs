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

        Shell.Current.FlyoutIsPresented = false;
        await GoToAsync(route);
    }
}
