using ApexPost.Branch.Converters;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Controls;

/// <summary>Reusable status badge. <see cref="Status"/> is a BindableProperty, so it works with {Binding Status}.</summary>
public partial class StatusBadge : ContentView
{
    public static readonly BindableProperty StatusProperty = BindableProperty.Create(
        nameof(Status),
        typeof(ShipmentStatus),
        typeof(StatusBadge),
        ShipmentStatus.Created,
        propertyChanged: (bindable, _, newValue) => ((StatusBadge)bindable).Show((ShipmentStatus)newValue));

    public StatusBadge()
    {
        InitializeComponent();
        Show(Status);
    }

    public ShipmentStatus Status
    {
        get => (ShipmentStatus)GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    // Purely visual: colour and text follow the status.
    private void Show(ShipmentStatus status)
    {
        Pill.BackgroundColor = StatusToColorConverter.ColorFor(status);
        BadgeText.Text = ShipmentStatusInfo.ToDisplayText(status);
    }
}
