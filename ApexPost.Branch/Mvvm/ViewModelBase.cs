using ApexPost.Branch.Services;

namespace ApexPost.Branch.Mvvm;

/// <summary>
/// Shared state of every screen: IsBusy while a call runs, and an error message with an optional retry. RunAsync
/// wraps each data call: a 401 ends the session (back to sign-in with "Session expired"); every other error becomes
/// a message on the screen; nothing crashes the app.
/// </summary>
public abstract class ViewModelBase : ObservableObject
{
    private bool isBusy;
    private string? errorMessage;
    private bool canRetry;

    protected ViewModelBase(AppServices services)
    {
        Services = services ?? throw new ArgumentNullException(nameof(services));
    }

    protected AppServices Services { get; }

    protected IShipmentDataService Data => Services.Data;

    public bool IsBusy
    {
        get => isBusy;
        protected set
        {
            if (SetProperty(ref isBusy, value))
            {
                OnPropertyChanged(nameof(IsNotBusy));
            }
        }
    }

    public bool IsNotBusy => !IsBusy;

    public string? ErrorMessage
    {
        get => errorMessage;
        protected set
        {
            if (SetProperty(ref errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>True after a network failure: the screen shows a Retry button.</summary>
    public bool CanRetry
    {
        get => canRetry;
        protected set => SetProperty(ref canRetry, value);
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
}
