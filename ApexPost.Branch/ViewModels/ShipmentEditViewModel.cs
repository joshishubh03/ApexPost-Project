using System.Collections.ObjectModel;
using System.Globalization;
using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Create and edit form (one ViewModel, two modes). Save is enabled when the required fields are filled (simple form
/// validation through CanExecute); the API is the final judge and its 400 errors are shown next to the matching
/// fields. Status changes go to the API's status endpoint. Delete asks for confirmation first.
/// </summary>
public sealed class ShipmentEditViewModel : ViewModelBase
{
    /// <summary>Branch cities offered by the Picker (the API has no branch field; MAUI-DESIGN.md).</summary>
    private static readonly string[] BranchCities = ["Bengaluru", "Delhi", "Indore", "Mumbai", "Pune", "Ujjain"];

    private readonly Shipment? original;
    private string trackingNumber = string.Empty;
    private string weightText = string.Empty;
    private string recipientName = string.Empty;
    private string recipientPhone = string.Empty;
    private string recipientAddress = string.Empty;
    private string? city;
    private ShipmentStatus selectedStatus;
    private string? trackingNumberError;
    private string? weightError;
    private string? recipientNameError;
    private string? recipientPhoneError;
    private string? recipientAddressError;
    private string? cityError;
    private string? statusError;
    private string? successMessage;

    /// <summary>Create mode.</summary>
    public ShipmentEditViewModel(AppServices services)
        : this(services, null)
    {
    }

    /// <summary>Edit mode when <paramref name="shipment"/> is not null.</summary>
    public ShipmentEditViewModel(AppServices services, Shipment? shipment)
        : base(services)
    {
        original = shipment;
        Cities = new ObservableCollection<string>(BranchCities);
        Statuses = new ObservableCollection<ShipmentStatus>(ShipmentStatusInfo.All);

        SaveCommand = new AsyncRelayCommand(SaveAsync, CanSave);
        CancelCommand = new AsyncRelayCommand(CancelAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => IsEditMode);

        if (shipment is not null)
        {
            trackingNumber = shipment.TrackingNumber;
            weightText = shipment.WeightKg.ToString("0.##", CultureInfo.CurrentCulture);
            recipientName = shipment.RecipientName;
            recipientPhone = shipment.RecipientPhone;
            recipientAddress = shipment.RecipientAddress;
            if (!Cities.Contains(shipment.City))
            {
                Cities.Add(shipment.City);
            }

            city = shipment.City;
            selectedStatus = shipment.Status;
        }
    }

    public ObservableCollection<string> Cities { get; }

    public ObservableCollection<ShipmentStatus> Statuses { get; }

    public AsyncRelayCommand SaveCommand { get; }

    public AsyncRelayCommand CancelCommand { get; }

    public AsyncRelayCommand DeleteCommand { get; }

    public bool IsEditMode => original is not null;

    public bool IsCreateMode => original is null;

    public string Title => original is null ? "New shipment" : $"Edit {original.TrackingNumber}";

    public string SaveText => original is null ? "Create shipment" : "Save changes";

    public string TrackingNumber { get => trackingNumber; set => SetField(ref trackingNumber, value ?? string.Empty, nameof(TrackingNumberError)); }

    public string WeightText { get => weightText; set => SetField(ref weightText, value ?? string.Empty, nameof(WeightError)); }

    public string RecipientName { get => recipientName; set => SetField(ref recipientName, value ?? string.Empty, nameof(RecipientNameError)); }

    public string RecipientPhone { get => recipientPhone; set => SetField(ref recipientPhone, value ?? string.Empty, nameof(RecipientPhoneError)); }

    public string RecipientAddress { get => recipientAddress; set => SetField(ref recipientAddress, value ?? string.Empty, nameof(RecipientAddressError)); }

    public string? City
    {
        get => city;
        set
        {
            if (SetProperty(ref city, value))
            {
                CityError = null;
                SaveCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public ShipmentStatus SelectedStatus
    {
        get => selectedStatus;
        set
        {
            if (SetProperty(ref selectedStatus, value))
            {
                StatusError = null;
            }
        }
    }

    public string? TrackingNumberError { get => trackingNumberError; private set => SetProperty(ref trackingNumberError, value); }

    public string? WeightError { get => weightError; private set => SetProperty(ref weightError, value); }

    public string? RecipientNameError { get => recipientNameError; private set => SetProperty(ref recipientNameError, value); }

    public string? RecipientPhoneError { get => recipientPhoneError; private set => SetProperty(ref recipientPhoneError, value); }

    public string? RecipientAddressError { get => recipientAddressError; private set => SetProperty(ref recipientAddressError, value); }

    public string? CityError { get => cityError; private set => SetProperty(ref cityError, value); }

    public string? StatusError { get => statusError; private set => SetProperty(ref statusError, value); }

    public string? SuccessMessage
    {
        get => successMessage;
        private set
        {
            if (SetProperty(ref successMessage, value))
            {
                OnPropertyChanged(nameof(HasSuccess));
            }
        }
    }

    public bool HasSuccess => !string.IsNullOrEmpty(SuccessMessage);

    /// <summary>Simple form validation: every required field has a value. Formats and ranges are the API's job.</summary>
    private bool CanSave() =>
        !string.IsNullOrWhiteSpace(TrackingNumber) &&
        !string.IsNullOrWhiteSpace(WeightText) &&
        !string.IsNullOrWhiteSpace(RecipientName) &&
        !string.IsNullOrWhiteSpace(RecipientPhone) &&
        !string.IsNullOrWhiteSpace(RecipientAddress) &&
        !string.IsNullOrWhiteSpace(City);

    private async Task SaveAsync()
    {
        ClearFieldErrors();
        SuccessMessage = null;
        var draft = new ShipmentDraft
        {
            TrackingNumber = TrackingNumber.Trim().ToUpperInvariant(),
            WeightKg = ParseWeight(WeightText),
            RecipientName = RecipientName.Trim(),
            RecipientPhone = RecipientPhone.Trim(),
            RecipientAddress = RecipientAddress.Trim(),
            City = City?.Trim() ?? string.Empty
        };

        if (original is null)
        {
            Shipment? created = null;
            if (await RunAsync(async () => created = await Data.CreateShipmentAsync(draft), ShowFieldErrors) && created is not null)
            {
                ResetForm();
                SuccessMessage = $"Shipment {created.TrackingNumber} was created.";
                await Shell.Current.GoToAsync("//shipments");
            }

            return;
        }

        var saved = await RunAsync(async () =>
        {
            await Data.UpdateShipmentAsync(original.TrackingNumber, draft);
            if (SelectedStatus != original.Status)
            {
                await Data.ChangeStatusAsync(original.TrackingNumber, SelectedStatus);
            }
        }, ShowFieldErrors);

        if (saved)
        {
            // Back to the list, which reloads from the API (ShipmentsChanged).
            await Shell.Current.Navigation.PopToRootAsync();
        }
    }

    private async Task DeleteAsync()
    {
        if (original is null)
        {
            return;
        }

        var confirmed = await Shell.Current.DisplayAlertAsync(
            "Delete shipment",
            $"Delete shipment {original.TrackingNumber}? This cannot be undone.",
            "Delete",
            "Cancel");
        if (!confirmed)
        {
            return;
        }

        if (await RunAsync(() => Data.DeleteShipmentAsync(original.TrackingNumber)))
        {
            await Shell.Current.Navigation.PopToRootAsync();
        }
    }

    private async Task CancelAsync()
    {
        if (original is null)
        {
            ResetForm();
            await Shell.Current.GoToAsync("//shipments");
        }
        else
        {
            await Shell.Current.Navigation.PopAsync();
        }
    }

    /// <summary>Puts each 400 error next to its field; anything else stays in the message at the top.</summary>
    private void ShowFieldErrors(DataServiceException exception)
    {
        if (exception.Kind == DataErrorKind.Forbidden && original is not null && SelectedStatus != original.Status)
        {
            StatusError = "Changing the status needs the Courier role; the details were saved.";
        }

        foreach (var (key, messages) in exception.FieldErrors)
        {
            var text = string.Join(" ", messages);
            switch (key)
            {
                case "trackingnumber": TrackingNumberError = text; break;
                case "weightkg": WeightError = text; break;
                case "recipientname": RecipientNameError = text; break;
                case "recipientphone": RecipientPhoneError = text; break;
                case "recipientaddress": RecipientAddressError = text; break;
                case "city": CityError = text; break;
                case "status": StatusError = text; break;
                default: ErrorMessage = $"{ErrorMessage} {text}".Trim(); break;
            }
        }
    }

    private void ClearFieldErrors()
    {
        TrackingNumberError = null;
        WeightError = null;
        RecipientNameError = null;
        RecipientPhoneError = null;
        RecipientAddressError = null;
        CityError = null;
        StatusError = null;
    }

    private void ResetForm()
    {
        TrackingNumber = string.Empty;
        WeightText = string.Empty;
        RecipientName = string.Empty;
        RecipientPhone = string.Empty;
        RecipientAddress = string.Empty;
        City = null;
        ClearFieldErrors();
        ErrorMessage = null;
    }

    /// <summary>Accepts "2.5" and "2,5"; anything else is sent as null and the API answers with a 400 for weightKg.</summary>
    private static decimal? ParseWeight(string text) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out var value) ||
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value)
            ? value
            : null;

    /// <summary>Sets a form field, clears its old error message and re-checks whether Save is allowed.</summary>
    private void SetField(ref string field, string value, string errorPropertyName, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (!SetProperty(ref field, value, propertyName))
        {
            return;
        }

        switch (errorPropertyName)
        {
            case nameof(TrackingNumberError): TrackingNumberError = null; break;
            case nameof(WeightError): WeightError = null; break;
            case nameof(RecipientNameError): RecipientNameError = null; break;
            case nameof(RecipientPhoneError): RecipientPhoneError = null; break;
            case nameof(RecipientAddressError): RecipientAddressError = null; break;
        }

        SaveCommand.NotifyCanExecuteChanged();
    }
}
