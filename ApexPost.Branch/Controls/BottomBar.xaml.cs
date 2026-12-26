using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.Controls;

/// <summary>
/// Floating bottom bar. <see cref="ActiveRoute"/> (a BindableProperty) highlights the current page; tapping the
/// active one does nothing, the others navigate with absolute Shell routes ("//shipments"). "Scan" (UC1) pushes
/// scanner?purpose=find from whichever page is showing.
/// </summary>
public partial class BottomBar : ContentView
{
    public static readonly BindableProperty ActiveRouteProperty = BindableProperty.Create(
        nameof(ActiveRoute), typeof(string), typeof(BottomBar), string.Empty,
        propertyChanged: (bindable, _, _) => ((BottomBar)bindable).Highlight());

    private readonly AsyncRelayCommand<string> navigateCommand;

    public BottomBar()
    {
        InitializeComponent();
        navigateCommand = new AsyncRelayCommand<string>(NavigateAsync);
        foreach (var button in Buttons)
        {
            button.Command = navigateCommand;
        }

        Highlight();
    }

    public string ActiveRoute
    {
        get => (string)GetValue(ActiveRouteProperty);
        set => SetValue(ActiveRouteProperty, value);
    }

    private Button[] Buttons => [DashboardButton, ShipmentsButton, ScanButton, SettingsButton];

    private Task NavigateAsync(string? target)
    {
        if (target == "scan")
        {
            return Shell.Current.GoToAsync($"{Routes.Scanner}?{Routes.Query.Purpose}={ScanPurpose.Find}");
        }

        return target is not null && target != ActiveRoute ? Shell.Current.GoToAsync($"//{target}") : Task.CompletedTask;
    }

    // Purely visual: the active route's button gets the "active" style; Scan has its own style.
    private void Highlight()
    {
        foreach (var button in Buttons)
        {
            var route = (string)button.CommandParameter;
            var key = route == "scan" ? "BottomBarScanButton" : route == ActiveRoute ? "BottomBarActiveButton" : "BottomBarButton";
            if (Application.Current?.Resources.TryGetValue(key, out var style) == true)
            {
                button.Style = (Style)style;
            }
        }
    }
}
