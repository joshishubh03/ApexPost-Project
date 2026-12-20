using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Today's totals and quick actions. Reloads by itself after any shipment changes.</summary>
public sealed class DashboardViewModel : ViewModelBase
{
    private string createdToday = "–";
    private string inTransit = "–";
    private string delivered = "–";
    private string failed = "–";
    private DateTime? lastUpdated;

    public DashboardViewModel(AppServices services)
        : base(services)
    {
        LoadCommand = new AsyncRelayCommand(LoadAsync);
        GoToShipmentsCommand = new AsyncRelayCommand(() => Shell.Current.GoToAsync("//shipments"));
        NewShipmentCommand = new AsyncRelayCommand(() => Shell.Current.GoToAsync("//newshipment"));
        SettingsCommand = new AsyncRelayCommand(() => Shell.Current.GoToAsync("//settings"));
        Data.ShipmentsChanged += (_, _) => LoadCommand.Execute(null);
        LoadCommand.Execute(null);
    }

    public AsyncRelayCommand LoadCommand { get; }

    public AsyncRelayCommand GoToShipmentsCommand { get; }

    public AsyncRelayCommand NewShipmentCommand { get; }

    public AsyncRelayCommand SettingsCommand { get; }

    public string Greeting => $"Hello, {Services.Session.User?.UserName ?? "colleague"}";

    public string CreatedToday { get => createdToday; private set => SetProperty(ref createdToday, value); }

    public string InTransit { get => inTransit; private set => SetProperty(ref inTransit, value); }

    public string Delivered { get => delivered; private set => SetProperty(ref delivered, value); }

    public string Failed { get => failed; private set => SetProperty(ref failed, value); }

    public DateTime? LastUpdated { get => lastUpdated; private set => SetProperty(ref lastUpdated, value); }

    private Task LoadAsync() => RunAsync(async () =>
    {
        var stats = await Data.GetDashboardStatsAsync();
        CreatedToday = stats.CreatedToday.ToString(System.Globalization.CultureInfo.CurrentCulture);
        InTransit = stats.InTransit.ToString(System.Globalization.CultureInfo.CurrentCulture);
        Delivered = stats.Delivered.ToString(System.Globalization.CultureInfo.CurrentCulture);
        Failed = stats.Failed.ToString(System.Globalization.CultureInfo.CurrentCulture);
        LastUpdated = DateTime.Now;
    });
}
