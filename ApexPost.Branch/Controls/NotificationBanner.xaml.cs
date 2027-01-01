using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;

namespace ApexPost.Branch.Controls;

/// <summary>
/// Week 10 (PN4): listens to <see cref="NotificationCenter.BannerRequested"/> while its page is loaded and shows the
/// notification only when its page is the one on screen. The listener is removed when the page unloads.
/// </summary>
public partial class NotificationBanner : ContentView
{
    public static readonly TimeSpan ShowFor = TimeSpan.FromSeconds(4);

    private AppNotification? current;
    private CancellationTokenSource? hideTimer;
    private NotificationCenter? attached;

    public NotificationBanner()
    {
        InitializeComponent();
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
    }

    /// <summary>Set once by App (the controls are created by XAML, so they cannot take it through a constructor).</summary>
    public static NotificationCenter? Source { get; set; }

    /// <summary>Set once by App: opens the shipment (or the Notifications page) for a tapped banner.</summary>
    public static Func<AppNotification, Task>? OpenHandler { get; set; }

    private void Attach()
    {
        if (attached is null && Source is not null)
        {
            attached = Source;
            attached.BannerRequested += OnBannerRequested;
        }
    }

    private void Detach()
    {
        if (attached is not null)
        {
            attached.BannerRequested -= OnBannerRequested;
            attached = null;
        }

        hideTimer?.Cancel();
    }

    private async void OnBannerRequested(object? sender, AppNotification notification)
    {
        if (!IsOnScreen())
        {
            return;
        }

        current = notification;
        TitleLabel.Text = notification.Title;
        BodyLabel.Text = notification.Body;
        OpenLabel.IsVisible = notification.HasTrackingNumber;

        hideTimer?.Cancel();
        var timer = hideTimer = new CancellationTokenSource();
        IsVisible = true;
        await this.FadeToAsync(1, 150);
        try
        {
            await Task.Delay(ShowFor, timer.Token);
            await HideAsync();
        }
        catch (TaskCanceledException)
        {
            // a newer banner replaced this one
        }
    }

    private async void OnTapped(object? sender, TappedEventArgs e)
    {
        hideTimer?.Cancel();
        var tapped = current;
        await HideAsync();
        if (tapped is null)
        {
            return;
        }

        Source?.MarkRead(tapped.Id);
        if (OpenHandler is not null)
        {
            await OpenHandler(tapped);
        }
    }

    private async Task HideAsync()
    {
        await this.FadeToAsync(0, 150);
        IsVisible = false;
    }

    private bool IsOnScreen()
    {
        Element? element = this;
        while (element is not null and not Page)
        {
            element = element.Parent;
        }

        return element is Page page && Shell.Current?.CurrentPage == page;
    }
}
