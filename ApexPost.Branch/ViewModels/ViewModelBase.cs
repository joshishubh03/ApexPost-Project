using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Shared state of every screen, on the MVVM Toolkit's ObservableObject: IsBusy while a call runs, an error message
/// with an optional retry, and a permission message with "Open settings". RunAsync wraps each data call: a 401 ends
/// the session (back to sign-in with "Session expired"); every other error becomes a message; nothing crashes.
/// </summary>
public abstract partial class ViewModelBase : ObservableObject
{
    protected ViewModelBase(AppServices services)
    {
        Services = services ?? throw new ArgumentNullException(nameof(services));
    }

    protected AppServices Services { get; }

    protected IShipmentDataService Data => Services.Data;

    /// <summary>
    /// Runs <paramref name="changed"/> after shipment changes until the session ends. The data service lives as long as
    /// the app, so without the removal every sign-in would leave the previous pages loading in the background.
    /// </summary>
    protected void ListenForShipmentChanges(Action changed)
    {
        void OnChanged(object? sender, EventArgs e) => changed();

        void OnEnded(object? sender, string? message)
        {
            Data.ShipmentsChanged -= OnChanged;
            Services.Session.Ended -= OnEnded;
        }

        Data.ShipmentsChanged += OnChanged;
        Services.Session.Ended += OnEnded;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    public partial bool IsBusy { get; protected set; }

    public bool IsNotBusy => !IsBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; protected set; }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>True after a network failure: the screen shows a Retry button.</summary>
    [ObservableProperty]
    public partial bool CanRetry { get; protected set; }

    /// <summary>Shown when a camera or location permission was refused.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPermissionProblem))]
    public partial string? PermissionMessage { get; protected set; }

    public bool HasPermissionProblem => !string.IsNullOrEmpty(PermissionMessage);

    [ObservableProperty]
    public partial bool CanOpenSettings { get; protected set; }

    /// <summary>Opens this app's page in the system settings, where a refused permission can be allowed.</summary>
    [RelayCommand]
    private void OpenSettings()
    {
        try
        {
            AppInfo.Current.ShowSettingsUI();
        }
        catch (Exception)
        {
            PermissionMessage = "Open the system settings, find ApexPost Branch and allow the permission there.";
        }
    }

    /// <summary>Shows the message for a permission answer; returns true when it was granted.</summary>
    protected bool ApplyPermission(PermissionOutcome outcome, string feature)
    {
        PermissionMessage = PermissionGate.Explain(outcome, feature);
        CanOpenSettings = outcome is PermissionOutcome.Denied or PermissionOutcome.DeniedPermanently;
        return outcome == PermissionOutcome.Granted;
    }

    /// <summary>Runs one data call with IsBusy, error messages and the 401 rule. Returns true when it succeeded.</summary>
    protected async Task<bool> RunAsync(Func<Task> work, Action<DataServiceException>? onError = null)
    {
        ErrorMessage = null;
        CanRetry = false;
        IsBusy = true;
        try
        {
            await work();
            return true;
        }
        catch (DataServiceException exception) when (exception.Kind == DataErrorKind.SessionExpired)
        {
            Services.Session.End(DataServiceException.Messages.SessionExpired);
            return false;
        }
        catch (DataServiceException exception)
        {
            ErrorMessage = exception.Message;
            CanRetry = exception.Kind == DataErrorKind.Network;
            onError?.Invoke(exception);
            return false;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception exception)
        {
            ErrorMessage = $"Something went wrong: {exception.Message}";
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Navigation that never throws into a command (a bad route becomes a message).</summary>
    protected async Task GoToAsync(string route, ShellNavigationQueryParameters? parameters = null)
    {
        try
        {
            if (parameters is null)
            {
                await Shell.Current.GoToAsync(route);
            }
            else
            {
                await Shell.Current.GoToAsync(route, parameters);
            }
        }
        catch (Exception exception)
        {
            ErrorMessage = $"Could not open that page: {exception.Message}";
        }
    }
}
