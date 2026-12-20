using ApexPost.Branch.Config;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Sign-in screen. The button stays disabled until both fields are filled; the API decides the rest.</summary>
public sealed class SignInViewModel : ViewModelBase
{
    private string userName = string.Empty;
    private string password = string.Empty;
    private string? infoMessage;

    public SignInViewModel(AppServices services, string? infoMessage = null)
        : base(services)
    {
        this.infoMessage = infoMessage;
        SignInCommand = new AsyncRelayCommand(SignInAsync, CanSignIn);
    }

    public AsyncRelayCommand SignInCommand { get; }

    public string UserName
    {
        get => userName;
        set
        {
            if (SetProperty(ref userName, value ?? string.Empty))
            {
                SignInCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string Password
    {
        get => password;
        set
        {
            if (SetProperty(ref password, value ?? string.Empty))
            {
                SignInCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>"Session expired" or "You have signed out", from the previous session.</summary>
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

    public string ApiAddress => ApiConfig.BaseAddress.ToString();

    public string SourceName => Data.SourceName;

    private bool CanSignIn() => !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrEmpty(Password);

    private async Task SignInAsync()
    {
        InfoMessage = null;
        await RunAsync(async () =>
        {
            var user = await Data.SignInAsync(UserName.Trim(), Password);
            Password = string.Empty;
            Services.Session.Start(user);
        });
    }
}
