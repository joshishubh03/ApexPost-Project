namespace ApexPost.Branch.Controls;

/// <summary>Reusable statistic card with three BindableProperties: Title, Value and AccentColor.</summary>
public partial class StatCard : ContentView
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(
        nameof(Title), typeof(string), typeof(StatCard), string.Empty,
        propertyChanged: (bindable, _, newValue) => ((StatCard)bindable).TitleLabel.Text = (string)newValue);

    public static readonly BindableProperty ValueProperty = BindableProperty.Create(
        nameof(Value), typeof(string), typeof(StatCard), "–",
        propertyChanged: (bindable, _, newValue) => ((StatCard)bindable).ValueLabel.Text = (string)newValue);

    public static readonly BindableProperty AccentColorProperty = BindableProperty.Create(
        nameof(AccentColor), typeof(Color), typeof(StatCard), Colors.SteelBlue,
        propertyChanged: (bindable, _, newValue) => ((StatCard)bindable).Accent.Color = (Color)newValue);

    public StatCard()
    {
        InitializeComponent();
        ValueLabel.Text = Value;
        Accent.Color = AccentColor;
    }

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    public Color AccentColor { get => (Color)GetValue(AccentColorProperty); set => SetValue(AccentColorProperty, value); }
}
