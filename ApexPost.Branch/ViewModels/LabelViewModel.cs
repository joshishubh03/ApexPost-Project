using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// UC4 printable label: label?trackingNumber=... shows a QR code and a Code 128 barcode of the tracking number with
/// the recipient city and weight. Without a tracking number it is a QR generator for any text (for example a code
/// to scan with UC1).
/// </summary>
public sealed partial class LabelViewModel(AppServices services) : ViewModelBase(services), IQueryAttributable
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLabel))]
    public partial Shipment? Shipment { get; private set; }

    public bool HasLabel => Shipment is not null;

    [ObservableProperty]
    public partial ImageSource? QrImage { get; private set; }

    [ObservableProperty]
    public partial ImageSource? BarcodeImage { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCustomCommand))]
    public partial string CustomText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ImageSource? CustomQrImage { get; private set; }

    [ObservableProperty]
    public partial string? CustomValue { get; private set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (Routes.ReadString(query, Routes.Query.TrackingNumber) is { } trackingNumber)
        {
            LoadCommand.Execute(trackingNumber.ToUpperInvariant());
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task LoadAsync(string? trackingNumber) => RunAsync(async () =>
    {
        if (string.IsNullOrEmpty(trackingNumber))
        {
            return;
        }

        var shipment = await Data.GetShipmentAsync(trackingNumber);
        QrImage = Services.Barcodes.QrCode(shipment.TrackingNumber);
        BarcodeImage = Services.Barcodes.Code128(shipment.TrackingNumber);
        Shipment = shipment;
    });

    private bool CanGenerateCustom() => !string.IsNullOrWhiteSpace(CustomText);

    [RelayCommand(CanExecute = nameof(CanGenerateCustom))]
    private void GenerateCustom()
    {
        CustomValue = CustomText.Trim();
        CustomQrImage = Services.Barcodes.QrCode(CustomValue);
    }
}
