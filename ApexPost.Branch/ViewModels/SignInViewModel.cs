using ApexPost.Branch.Config;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>Sign-in screen. The button stays disabled until both fields are filled; the API decides the rest.</summary>
public sealed partial class SignInViewModel : ViewModelBase
{
    public SignInViewModel(AppServices services, string? infoMessage = null)
        : base(services)
    {
        InfoMessage = infoMessage;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string UserName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string Password { get; set; } = string.Empty;

    /// <summary>"Session expired" or "You have signed out", from the previous session.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInfo))]
    public partial string? InfoMessage { get; private set; }

    public bool HasInfo => !string.IsNullOrEmpty(InfoMessage);

    public string ApiAddress => ApiConfig.BaseAddress.ToString();

    public string SourceName => Data.SourceName;

    private bool CanSignIn() => !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrEmpty(Password);

    [RelayCommand(CanExecute = nameof(CanSignIn), AllowConcurrentExecutions = false)]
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
