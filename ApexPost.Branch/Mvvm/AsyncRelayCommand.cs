using System.Diagnostics;
using System.Windows.Input;

namespace ApexPost.Branch.Mvvm;

/// <summary>
/// ICommand for async work (sign-in, load, refresh, save, delete). While it runs, CanExecute is false, so a double
/// tap cannot start it twice (no duplicate shipments) and bound buttons show as disabled. Exceptions never escape
/// the async void Execute: ViewModels turn expected errors into messages, and anything unexpected is logged here
/// instead of crashing the app.
/// </summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<object?, Task> execute;
    private readonly Func<object?, bool>? canExecute;
    private bool isRunning;

    public AsyncRelayCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null)
    {
        this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
        this.canExecute = canExecute;
    }

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
        ArgumentNullException.ThrowIfNull(execute);
    }

    public event EventHandler? CanExecuteChanged;

    public bool IsRunning
    {
        get => isRunning;
        private set
        {
            isRunning = value;
            NotifyCanExecuteChanged();
        }
    }

    public bool CanExecute(object? parameter) => !IsRunning && (canExecute?.Invoke(parameter) ?? true);

    public async void Execute(object? parameter) => await ExecuteAsync(parameter);

    public async Task ExecuteAsync(object? parameter = null)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        IsRunning = true;
        try
        {
            await execute(parameter);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Unhandled error in a command: {exception}");
        }
        finally
        {
            IsRunning = false;
        }
    }

    /// <summary>Tells bound controls to call CanExecute again.</summary>
    public void NotifyCanExecuteChanged()
    {
        if (MainThread.IsMainThread)
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            MainThread.BeginInvokeOnMainThread(() => CanExecuteChanged?.Invoke(this, EventArgs.Empty));
        }
    }
}
