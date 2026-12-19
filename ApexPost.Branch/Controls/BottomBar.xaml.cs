using ApexPost.Branch.Mvvm;

namespace ApexPost.Branch.Controls;

/// <summary>
/// Floating bottom bar. <see cref="ActiveRoute"/> (a BindableProperty) highlights the current page; tapping the
/// active one does nothing, the others navigate with absolute Shell routes ("//shipments").
/// </summary>
public partial class BottomBar : ContentView
{
    public static readonly BindableProperty ActiveRouteProperty = BindableProperty.Create(
        nameof(ActiveRoute), typeof(string), typeof(BottomBar), string.Empty,
        propertyChanged: (bindable, _, _) => ((BottomBar)bindable).Highlight());

    private readonly AsyncRelayCommand navigateCommand;

    public BottomBar()
    {
        InitializeComponent();
        navigateCommand = new AsyncRelayCommand(NavigateAsync);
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

    private Button[] Buttons => [DashboardButton, ShipmentsButton, SettingsButton];

    /// <summary>Does not navigate again to the page that is already shown.</summary>
    private Task NavigateAsync(object? route) =>
        route is string target && target != ActiveRoute ? Shell.Current.GoToAsync($"//{target}") : Task.CompletedTask;

    // Purely visual: the active route's button gets the "active" style.
    private void Highlight()
    {
        foreach (var button in Buttons)
        {
            var active = (string)button.CommandParameter == ActiveRoute;
            if (Application.Current?.Resources.TryGetValue(active ? "BottomBarActiveButton" : "BottomBarButton", out var style) == true)
            {
                button.Style = (Style)style;
            }
        }
    }
}
