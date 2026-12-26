using System.Globalization;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>Today's totals and quick actions (Week 9 adds the branch tools). Reloads after any shipment change.</summary>
public sealed partial class DashboardViewModel : ViewModelBase
{
    public DashboardViewModel(AppServices services)
        : base(services)
    {
        Data.ShipmentsChanged += (_, _) => LoadCommand.Execute(null);
    }

    public string Greeting => $"Hello, {Services.Session.User?.UserName ?? "colleague"}";

    [ObservableProperty]
    public partial string CreatedToday { get; private set; } = "–";

    [ObservableProperty]
    public partial string InTransit { get; private set; } = "–";

    [ObservableProperty]
    public partial string Delivered { get; private set; } = "–";

    [ObservableProperty]
    public partial string Failed { get; private set; } = "–";

    [ObservableProperty]
    public partial DateTime? LastUpdated { get; private set; }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task LoadAsync() => RunAsync(async () =>
    {
        var stats = await Data.GetDashboardStatsAsync();
        CreatedToday = stats.CreatedToday.ToString(CultureInfo.CurrentCulture);
        InTransit = stats.InTransit.ToString(CultureInfo.CurrentCulture);
        Delivered = stats.Delivered.ToString(CultureInfo.CurrentCulture);
        Failed = stats.Failed.ToString(CultureInfo.CurrentCulture);
        LastUpdated = DateTime.Now;
    });

    [RelayCommand]
    private Task GoToShipmentsAsync() => GoToAsync($"//{Routes.Shipments}");

    [RelayCommand]
    private Task NewShipmentAsync() => GoToAsync($"//{Routes.NewShipment}");

    [RelayCommand]
    private Task GoToSettingsAsync() => GoToAsync($"//{Routes.Settings}");

    [RelayCommand]
    private Task ScanAsync() => GoToAsync($"{Routes.Scanner}?{Routes.Query.Purpose}={ScanPurpose.Find}");

    /// <summary>Quick action tiles: the parameter is the registered route.</summary>
    [RelayCommand]
    private Task OpenToolAsync(string? route) => string.IsNullOrEmpty(route) ? Task.CompletedTask : GoToAsync(route);
}
