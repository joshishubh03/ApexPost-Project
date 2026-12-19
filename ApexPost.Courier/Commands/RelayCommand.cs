using System.Windows.Input;

namespace ApexPost.Courier.Commands;

/// <summary>
/// Stage 2: a small, reusable <see cref="ICommand"/>. It holds no logic of its own; it forwards Execute and
/// CanExecute to delegates that the ViewModel supplies, so every ViewModel can reuse this one class.
/// Synchronous only: long-running async work needs an async command with its own running state.
/// </summary>
public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> execute;
    private readonly Predicate<object?>? canExecute;

    public RelayCommand(Action<object?> execute, Predicate<object?>? canExecute = null)
    {
        this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
        this.canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    /// <summary>No predicate means the command is always allowed.</summary>
    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => execute(parameter);

    /// <summary>Raises CanExecuteChanged so a bound button calls CanExecute again.</summary>
    public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
