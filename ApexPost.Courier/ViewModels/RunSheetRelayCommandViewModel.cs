using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using ApexPost.Courier.Commands;
using ApexPost.Courier.Models;

namespace ApexPost.Courier.ViewModels;

/// <summary>
/// Stage 2: every button action is the same reusable <see cref="RelayCommand"/> class. Delete and Edit receive the
/// row's <see cref="DeliveryStop"/> through CommandParameter. Also covers the lab exercises: Clear, Edit,
/// delete confirmation and a command that depends on the collection (Clear all).
/// </summary>
public sealed class RunSheetRelayCommandViewModel : INotifyPropertyChanged
{
    private string trackingNumber = string.Empty;
    private string city = string.Empty;
    private int nextId = 2;
    private DeliveryStop? editingStop;
    private DeliveryStop? stopPendingDelete;

    public RunSheetRelayCommandViewModel()
    {
        SaveStopCommand = new RelayCommand(execute: _ => SaveStop(), canExecute: _ => CanSaveStop());
        DeleteStopCommand = new RelayCommand(execute: AskToDelete, canExecute: item => item is DeliveryStop);
        EditStopCommand = new RelayCommand(execute: StartEdit, canExecute: item => item is DeliveryStop);
        ClearCommand = new RelayCommand(execute: _ => ClearForm(), canExecute: _ => CanClearForm());
        ConfirmDeleteCommand = new RelayCommand(execute: _ => ConfirmDelete(), canExecute: _ => HasPendingDelete);
        CancelDeleteCommand = new RelayCommand(execute: _ => SetPendingDelete(null), canExecute: _ => HasPendingDelete);
        ClearAllStopsCommand = new RelayCommand(execute: _ => ClearAllStops(), canExecute: _ => Stops.Count > 0);

        // Exercise 4: a command that depends on the collection is told to re-check when the collection changes.
        Stops.CollectionChanged += OnStopsChanged;

        Stops.Add(new DeliveryStop { Id = 1, TrackingNumber = "APX-10000001", City = "Pune" });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<DeliveryStop> Stops { get; } = new();

    /// <summary>Adds a new stop, or saves the changes to the stop being edited.</summary>
    public RelayCommand SaveStopCommand { get; }

    /// <summary>Takes the row's stop as its parameter. Asks for confirmation instead of deleting straight away.</summary>
    public RelayCommand DeleteStopCommand { get; }

    /// <summary>Exercise 2: takes the row's stop as its parameter and copies it into the form.</summary>
    public RelayCommand EditStopCommand { get; }

    /// <summary>Exercise 1: clears both inputs and cancels an edit. Enabled only when there is something to clear.</summary>
    public RelayCommand ClearCommand { get; }

    /// <summary>Exercise 3: second step of a delete. The confirmation lives in the ViewModel, not in RelayCommand.</summary>
    public RelayCommand ConfirmDeleteCommand { get; }

    public RelayCommand CancelDeleteCommand { get; }

    /// <summary>Exercise 4: enabled only while the run sheet has at least one stop.</summary>
    public RelayCommand ClearAllStopsCommand { get; }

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
            SaveStopCommand.NotifyCanExecuteChanged();
            ClearCommand.NotifyCanExecuteChanged();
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
            SaveStopCommand.NotifyCanExecuteChanged();
            ClearCommand.NotifyCanExecuteChanged();
        }
    }

    public bool IsEditing => editingStop is not null;

    public string FormTitle => IsEditing ? $"Edit stop {editingStop!.TrackingNumber}" : "Add a stop";

    public string SaveButtonText => IsEditing ? "Save changes" : "Add stop";

    public bool HasPendingDelete => stopPendingDelete is not null;

    public string PendingDeleteMessage =>
        stopPendingDelete is null ? string.Empty : $"Remove {stopPendingDelete.TrackingNumber} ({stopPendingDelete.City}) from the run sheet?";

    public string StopCountText => $"Stops ({Stops.Count})";

    private bool CanSaveStop() =>
        !string.IsNullOrWhiteSpace(TrackingNumber) &&
        !string.IsNullOrWhiteSpace(City);

    private bool CanClearForm() =>
        IsEditing ||
        !string.IsNullOrWhiteSpace(TrackingNumber) ||
        !string.IsNullOrWhiteSpace(City);

    private void SaveStop()
    {
        var stop = new DeliveryStop
        {
            Id = editingStop?.Id ?? nextId++,
            TrackingNumber = TrackingNumber.Trim().ToUpperInvariant(),
            City = City.Trim()
        };

        var index = editingStop is null ? -1 : Stops.IndexOf(editingStop);
        if (index >= 0)
        {
            // Replacing the item raises a Replace notification, so the CollectionView redraws that one row.
            Stops[index] = stop;
        }
        else
        {
            Stops.Add(stop);
        }

        ClearForm();
    }

    private void StartEdit(object? parameter)
    {
        if (parameter is not DeliveryStop stop)
        {
            return;
        }

        SetEditingStop(stop);
        TrackingNumber = stop.TrackingNumber;
        City = stop.City;
    }

    private void ClearForm()
    {
        SetEditingStop(null);
        TrackingNumber = string.Empty;
        City = string.Empty;
    }

    private void AskToDelete(object? parameter)
    {
        if (parameter is DeliveryStop stop)
        {
            SetPendingDelete(stop);
        }
    }

    private void ConfirmDelete()
    {
        if (stopPendingDelete is not { } stop)
        {
            return;
        }

        SetPendingDelete(null);
        Stops.Remove(stop);

        if (ReferenceEquals(stop, editingStop))
        {
            ClearForm();
        }
    }

    private void ClearAllStops()
    {
        SetPendingDelete(null);
        Stops.Clear();
        ClearForm();
    }

    private void SetEditingStop(DeliveryStop? stop)
    {
        editingStop = stop;
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(FormTitle));
        OnPropertyChanged(nameof(SaveButtonText));
        ClearCommand.NotifyCanExecuteChanged();
    }

    private void SetPendingDelete(DeliveryStop? stop)
    {
        stopPendingDelete = stop;
        OnPropertyChanged(nameof(HasPendingDelete));
        OnPropertyChanged(nameof(PendingDeleteMessage));
        ConfirmDeleteCommand.NotifyCanExecuteChanged();
        CancelDeleteCommand.NotifyCanExecuteChanged();
    }

    private void OnStopsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(StopCountText));
        ClearAllStopsCommand.NotifyCanExecuteChanged();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
