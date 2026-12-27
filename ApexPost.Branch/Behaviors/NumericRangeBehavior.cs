using System.Globalization;

namespace ApexPost.Branch.Behaviors;

/// <summary>
/// Entry behavior for numbers with a range (the shipment weight, 0.1-70 kg as in the API): marks the field invalid
/// (red text) while the text is not a number in [Minimum, Maximum]. Accepts "2.5" and "2,5". Empty is not marked
/// (the form's required check handles it). <see cref="IsValid"/> is OneWayToSource-bound to the ViewModel.
/// </summary>
public sealed class NumericRangeBehavior : Behavior<Entry>
{
    public static readonly BindableProperty MinimumProperty = BindableProperty.Create(
        nameof(Minimum), typeof(double), typeof(NumericRangeBehavior), double.MinValue);

    public static readonly BindableProperty MaximumProperty = BindableProperty.Create(
        nameof(Maximum), typeof(double), typeof(NumericRangeBehavior), double.MaxValue);

    public static readonly BindableProperty IsValidProperty = BindableProperty.Create(
        nameof(IsValid), typeof(bool), typeof(NumericRangeBehavior), true, BindingMode.OneWayToSource);

    private Entry? entry;

    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }

    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    public bool IsValid { get => (bool)GetValue(IsValidProperty); set => SetValue(IsValidProperty, value); }

    protected override void OnAttachedTo(Entry bindable)
    {
        base.OnAttachedTo(bindable);
        entry = bindable;
        bindable.TextChanged += OnTextChanged;
        bindable.BindingContextChanged += OnBindingContextChanged;
        BindingContext = bindable.BindingContext;
    }

    protected override void OnDetachingFrom(Entry bindable)
    {
        bindable.TextChanged -= OnTextChanged;
        bindable.BindingContextChanged -= OnBindingContextChanged;
        entry = null;
        base.OnDetachingFrom(bindable);
    }

    private void OnBindingContextChanged(object? sender, EventArgs e) => BindingContext = entry?.BindingContext;

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        var text = e.NewTextValue ?? string.Empty;
        var valid = text.Length == 0 || (TryParse(text, out var number) && number >= Minimum && number <= Maximum);
        IsValid = valid;
        if (entry is not null)
        {
            if (valid)
            {
                entry.ClearValue(InputView.TextColorProperty); // back to the themed style
            }
            else
            {
                entry.TextColor = ErrorColor();
            }
        }
    }

    private static bool TryParse(string text, out double number) =>
        double.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out number) ||
        double.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out number);

    private static Color ErrorColor() =>
        Application.Current?.Resources.TryGetValue("ErrorText", out var value) == true && value is Color color ? color : Colors.Red;
}
