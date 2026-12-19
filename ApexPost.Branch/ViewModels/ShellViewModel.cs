using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Flyout header and footer: who is signed in, and Sign out.</summary>
public sealed class ShellViewModel(AppServices services) : ViewModelBase(services)
{
    private RelayCommand? signOutCommand;

    public string UserName => Services.Session.User?.UserName ?? string.Empty;

    public string RolesText => Services.Session.User?.RolesText ?? string.Empty;

    public string SourceName => Data.SourceName;

    public RelayCommand SignOutCommand => signOutCommand ??= new RelayCommand(() => Services.Session.End("You have signed out."));
}
