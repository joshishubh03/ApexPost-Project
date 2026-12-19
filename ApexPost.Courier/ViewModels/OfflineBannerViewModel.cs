using System.ComponentModel;
using System.Runtime.CompilerServices;
using ApexPost.Courier.Commands;
using ApexPost.Courier.Core.Resilience;

namespace ApexPost.Courier.ViewModels;

/// <summary>
/// Exercise 5: the same <see cref="RelayCommand"/> class reused in another ViewModel (no copy of its code).
/// Decides what the red offline banner says and lets the courier dismiss it; it comes back when the state changes.
/// </summary>
public sealed class OfflineBannerViewModel : INotifyPropertyChanged
{
    private const string NoNetworkMessage = "No network – scans are saved on this device";

    private string message = string.Empty;
    private bool dismissed;

    public OfflineBannerViewModel()
    {
        DismissCommand = new RelayCommand(execute: _ => Dismiss(), canExecute: _ => IsShowing);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public RelayCommand DismissCommand { get; }

    public string Message => message;

    public bool IsShowing => message.Length > 0 && !dismissed;

    /// <summary>Called by the view (on the UI thread) whenever the circuit or the connectivity changes.</summary>
    public void Update(bool serverUnavailable, bool online)
    {
        var next = serverUnavailable
            ? CourierResilience.OfflineBanner
            : online ? string.Empty : NoNetworkMessage;

        if (next == message)
        {
            return;
        }

        // A new problem shows the banner again, even if the previous one was dismissed.
        message = next;
        dismissed = false;
        OnPropertyChanged(nameof(Message));
        RaiseShowingChanged();
    }

    private void Dismiss()
    {
        dismissed = true;
        RaiseShowingChanged();
    }

    private void RaiseShowingChanged()
    {
        OnPropertyChanged(nameof(IsShowing));
        DismissCommand.NotifyCanExecuteChanged();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
