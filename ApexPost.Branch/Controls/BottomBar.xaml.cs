using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Offline;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.Controls;

/// <summary>
/// Floating bottom bar. <see cref="ActiveRoute"/> (a BindableProperty) highlights the current page; tapping the
/// active one does nothing, the others navigate with absolute Shell routes ("//shipments"). "Scan" (UC1) pushes
/// scanner?purpose=find from whichever page is showing. Week 10 (PN5): "Alerts" opens the Notifications page and
/// shows the unread count; the count follows the notifications collection's change listener (no polling), and this
/// control stops listening when it unloads.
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
        Loaded += (_, _) => AttachCount();
        Unloaded += (_, _) => DetachCount();
    }

    /// <summary>Set once by App (the control is created by XAML, so it cannot take it through a constructor).</summary>
    public static NotificationCenter? Notifications { get; set; }

    private NotificationCenter? attached;

    public string ActiveRoute
    {
        get => (string)GetValue(ActiveRouteProperty);
        set => SetValue(ActiveRouteProperty, value);
    }

    private Button[] Buttons => [DashboardButton, ShipmentsButton, ScanButton, AlertsButton, SettingsButton];

    private void AttachCount()
    {
        if (attached is null && Notifications is not null)
        {
            attached = Notifications;
            attached.UnreadCountChanged += OnUnreadCountChanged;
        }

        ShowCount();
    }

    private void DetachCount()
    {
        if (attached is not null)
        {
            attached.UnreadCountChanged -= OnUnreadCountChanged;
            attached = null;
        }
    }

    private void OnUnreadCountChanged(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(ShowCount);

    private void ShowCount()
    {
        var unread = Notifications?.UnreadCount ?? 0;
        AlertsButton.Text = unread > 0 ? $"Alerts ({unread})" : "Alerts";
        SemanticProperties.SetDescription(AlertsButton, unread > 0 ? $"Notifications, {unread} unread" : "Notifications");
    }

    private Task NavigateAsync(string? target)
    {
        if (target == "scan")
        {
            return Shell.Current.GoToAsync($"{Routes.Scanner}?{Routes.Query.Purpose}={ScanPurpose.Find}");
        }

        if (target == Routes.Notifications)
        {
            return ActiveRoute == Routes.Notifications ? Task.CompletedTask : Shell.Current.GoToAsync(Routes.Notifications);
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
