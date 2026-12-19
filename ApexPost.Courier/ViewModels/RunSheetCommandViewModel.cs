using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using ApexPost.Courier.Models;

namespace ApexPost.Courier.ViewModels;

/// <summary>
/// Stage 1: the button action is an <see cref="ICommand"/> built with MAUI's ready-made <see cref="Command"/>.
/// The page has no Clicked handler; its Add button binds to <see cref="AddStopCommand"/>.
/// </summary>
public sealed class RunSheetCommandViewModel : INotifyPropertyChanged
{
    private string trackingNumber = string.Empty;
    private string city = string.Empty;
    private int nextId = 1;

    public RunSheetCommandViewModel()
    {
        // Execute = what the button does; CanExecute = whether the button is enabled right now.
        AddStopCommand = new Command(execute: AddStop, canExecute: CanAddStop);

        Stops.Add(new DeliveryStop { Id = nextId++, TrackingNumber = "APX-10000001", City = "Pune" });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<DeliveryStop> Stops { get; } = new();

    /// <summary>Exposed as the ICommand interface: the view only needs Execute, CanExecute and CanExecuteChanged.</summary>
    public ICommand AddStopCommand { get; }

    public string TrackingNumber
    {
        get => trackingNumber;
        set
        {
            value ??= string.Empty;
            if (trackingNumber == value)
            {
                return;
            }

            trackingNumber = value;
            OnPropertyChanged();

            // Ask the button to call CanExecute again (this raises CanExecuteChanged).
            ((Command)AddStopCommand).ChangeCanExecute();
        }
    }

    public string City
    {
        get => city;
        set
        {
            value ??= string.Empty;
            if (city == value)
            {
                return;
            }

            city = value;
            OnPropertyChanged();
            ((Command)AddStopCommand).ChangeCanExecute();
        }
    }

    private bool CanAddStop() =>
        !string.IsNullOrWhiteSpace(TrackingNumber) &&
        !string.IsNullOrWhiteSpace(City);

    private void AddStop()
    {
        Stops.Add(new DeliveryStop
        {
            Id = nextId++,
            TrackingNumber = TrackingNumber.Trim().ToUpperInvariant(),
            City = City.Trim()
        });

        // Clearing the inputs also disables the button again (the setters call ChangeCanExecute).
        TrackingNumber = string.Empty;
        City = string.Empty;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
