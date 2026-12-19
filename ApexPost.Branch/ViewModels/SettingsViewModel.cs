using System.Collections.ObjectModel;
using ApexPost.Branch.Config;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Theme switch, the API address in use, and Sign out.</summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private string selectedTheme;
    private string? infoMessage;

    public SettingsViewModel(AppServices services)
        : base(services)
    {
        Themes = new ObservableCollection<string>(ThemeManager.Choices);
        selectedTheme = services.Themes.Current;
        SignOutCommand = new RelayCommand(() => Services.Session.End("You have signed out."));
        InvalidateSessionCommand = new RelayCommand(() =>
        {
            Data.InvalidateSessionForTesting();
            InfoMessage = "The token was replaced with an invalid one. The next request gets 401 and returns to sign-in.";
        });
    }

    public ObservableCollection<string> Themes { get; }

    public RelayCommand SignOutCommand { get; }

    public RelayCommand InvalidateSessionCommand { get; }

    public string SelectedTheme
    {
        get => selectedTheme;
        set
        {
            if (value is not null && SetProperty(ref selectedTheme, value))
            {
                Services.Themes.Apply(value);
            }
        }
    }

    public string ApiAddress => ApiConfig.BaseAddress.ToString();

    public string SourceName => Data.SourceName;

    public string PlatformName => ApiConfig.PlatformName;

    public string UserName => Services.Session.User?.UserName ?? string.Empty;

    public string RolesText => Services.Session.User?.RolesText ?? string.Empty;

    public string ExpiresText => Services.Session.User is { } user
        ? $"Session valid until {user.ExpiresAtUtc.LocalDateTime:t}"
        : string.Empty;

#if DEBUG
    public bool ShowTestingTools => true;
#else
    public bool ShowTestingTools => false;
#endif

    public string? InfoMessage
    {
        get => infoMessage;
        private set
        {
            if (SetProperty(ref infoMessage, value))
            {
                OnPropertyChanged(nameof(HasInfo));
            }
        }
    }

    public bool HasInfo => !string.IsNullOrEmpty(InfoMessage);
}
