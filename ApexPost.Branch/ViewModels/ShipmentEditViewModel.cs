using System.Collections.ObjectModel;
using System.Globalization;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Create and edit form (one ViewModel, three ways in):
/// - the "New shipment" flyout item: empty create form;
/// - shipment-edit?newTrackingNumber=APX-...: create form with the scanned number filled in (UC1);
/// - shipment-edit?trackingNumber=APX-...: edit; the shipment is reloaded from the API (decision D6).
/// Save is enabled when the required fields are filled; the API is the final judge and its 400 errors are shown next
/// to the matching fields.
/// </summary>
public sealed partial class ShipmentEditViewModel : ViewModelBase, IQueryAttributable
{
    /// <summary>Branch cities offered by the Picker (the API has no branch field; MAUI-DESIGN.md).</summary>
    private static readonly string[] BranchCities = ["Bengaluru", "Bhopal", "Delhi", "Hyderabad", "Indore", "Mumbai", "Pune", "Ujjain"];

    /// <summary>True when this form was pushed by route (not the flyout's root page).</summary>
    private bool openedByRoute;

    public ShipmentEditViewModel(AppServices services)
        : base(services)
    {
        Cities = new ObservableCollection<string>(BranchCities);
        Statuses = new ObservableCollection<ShipmentStatus>(ShipmentStatusInfo.All);
    }

    public ObservableCollection<string> Cities { get; }

    public ObservableCollection<ShipmentStatus> Statuses { get; }

    /// <summary>The shipment being edited; null in create mode.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditMode), nameof(IsCreateMode), nameof(Title), nameof(SaveText))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand), nameof(SaveCommand))]
    public partial Shipment? Original { get; private set; }

    public bool IsEditMode => Original is not null;

    public bool IsCreateMode => Original is null;

    public string Title => Original is null ? "New shipment" : $"Edit {Original.TrackingNumber}";

    public string SaveText => Original is null ? "Create shipment" : "Save changes";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string TrackingNumber { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string WeightText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string RecipientName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string RecipientPhone { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string RecipientAddress { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string? City { get; set; }

    [ObservableProperty]
    public partial ShipmentStatus SelectedStatus { get; set; }

    /// <summary>Set by TrackingNumberBehavior (OneWayToSource) while the field does not match APX-########.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsTrackingNumberValid { get; set; }

    /// <summary>Set by NumericRangeBehavior (OneWayToSource) while the weight is outside 0.1-70 kg.</summary>
    [ObservableProperty]
    public partial bool IsWeightInRange { get; set; } = true;

    [ObservableProperty]
    public partial string? TrackingNumberError { get; private set; }

    [ObservableProperty]
    public partial string? WeightError { get; private set; }

    [ObservableProperty]
    public partial string? RecipientNameError { get; private set; }

    [ObservableProperty]
    public partial string? RecipientPhoneError { get; private set; }

    [ObservableProperty]
    public partial string? RecipientAddressError { get; private set; }

    [ObservableProperty]
    public partial string? CityError { get; private set; }

    [ObservableProperty]
    public partial string? StatusError { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuccess))]
    public partial string? SuccessMessage { get; private set; }

    public bool HasSuccess => !string.IsNullOrEmpty(SuccessMessage);

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (Routes.ReadString(query, Routes.Query.TrackingNumber) is { } editNumber)
        {
            openedByRoute = true;
            LoadCommand.Execute(editNumber.ToUpperInvariant());
        }
        else if (Routes.ReadString(query, Routes.Query.NewTrackingNumber) is { } newNumber)
        {
            openedByRoute = true;
            ResetForm();
            TrackingNumber = newNumber.ToUpperInvariant();
        }
    }

    /// <summary>Edit mode: reload the shipment by ID from the API.</summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task LoadAsync(string? trackingNumber) => RunAsync(async () =>
    {
        if (string.IsNullOrEmpty(trackingNumber))
        {
            return;
        }

        var shipment = await Data.GetShipmentAsync(trackingNumber);
        TrackingNumber = shipment.TrackingNumber;
        WeightText = shipment.WeightKg.ToString("0.##", CultureInfo.CurrentCulture);
        RecipientName = shipment.RecipientName;
        RecipientPhone = shipment.RecipientPhone;
        RecipientAddress = shipment.RecipientAddress;
        if (!Cities.Contains(shipment.City))
        {
            Cities.Add(shipment.City);
        }

        City = shipment.City;
        SelectedStatus = shipment.Status;
        Original = shipment;
    });

    // Typing in a field clears its old API error.
    partial void OnTrackingNumberChanged(string value) => TrackingNumberError = null;

    partial void OnWeightTextChanged(string value) => WeightError = null;

    partial void OnRecipientNameChanged(string value) => RecipientNameError = null;

    partial void OnRecipientPhoneChanged(string value) => RecipientPhoneError = null;

    partial void OnRecipientAddressChanged(string value) => RecipientAddressError = null;

    partial void OnCityChanged(string? value) => CityError = null;

    partial void OnSelectedStatusChanged(ShipmentStatus value) => StatusError = null;

    /// <summary>Simple form validation: required fields are filled and the tracking number has the right format.</summary>
    private bool CanSave() =>
        (IsEditMode || IsTrackingNumberValid || TrackingNumbers.IsValid(TrackingNumber)) &&
        !string.IsNullOrWhiteSpace(WeightText) &&
        !string.IsNullOrWhiteSpace(RecipientName) &&
        !string.IsNullOrWhiteSpace(RecipientPhone) &&
        !string.IsNullOrWhiteSpace(RecipientAddress) &&
        !string.IsNullOrWhiteSpace(City);

    [RelayCommand(CanExecute = nameof(CanSave), AllowConcurrentExecutions = false)]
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

        var original = Original;
        if (original is null)
        {
            Shipment? created = null;
            if (await RunAsync(async () => created = await Data.CreateShipmentAsync(draft), ShowFieldErrors) && created is not null)
            {
                var details = $"{Routes.ShipmentDetails}?{Routes.Query.TrackingNumber}={Routes.Encode(created.TrackingNumber)}";
                ResetForm();
                // "../route" replaces this form with the new shipment's details; from the flyout page the absolute
                // route opens it on the Shipments tab.
                await GoToAsync(openedByRoute ? $"../{details}" : $"//{Routes.Shipments}/{details}");
            }

            return;
        }

        var saved = await RunAsync(async () =>
        {
            // Week 10: details are saved only when they changed (that needs the server); a status change alone
            // goes through the outbox, so it also works offline (OF3).
            var detailsChanged = draft.WeightKg != original.WeightKg ||
                                 draft.RecipientName != original.RecipientName ||
                                 (draft.RecipientPhone != original.RecipientPhone && !original.RecipientPhone.StartsWith('•')) ||
                                 draft.RecipientAddress != original.RecipientAddress ||
                                 draft.City != original.City;
            if (detailsChanged)
            {
                await Data.UpdateShipmentAsync(original.TrackingNumber, draft);
            }

            if (SelectedStatus != original.Status)
            {
                await Data.ChangeStatusAsync(original.TrackingNumber, SelectedStatus);
            }
        }, ShowFieldErrors);

        if (saved)
        {
            // Back to the details page, which reloads from the API when it appears.
            await GoToAsync("..");
        }
    }

    private bool CanDelete() => IsEditMode;

    [RelayCommand(CanExecute = nameof(CanDelete), AllowConcurrentExecutions = false)]
    private async Task DeleteAsync()
    {
        var original = Original;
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
            // The details page under this one shows a deleted shipment, so go back to the list.
            await GoToAsync($"//{Routes.Shipments}");
        }
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (openedByRoute)
        {
            await GoToAsync("..");
            return;
        }

        ResetForm();
        await GoToAsync($"//{Routes.Shipments}");
    }

    /// <summary>Puts each 400 error next to its field; anything else stays in the message at the top.</summary>
    private void ShowFieldErrors(DataServiceException exception)
    {
        if (exception.Kind == DataErrorKind.Forbidden && Original is { } original && SelectedStatus != original.Status)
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
        Original = null;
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
}
