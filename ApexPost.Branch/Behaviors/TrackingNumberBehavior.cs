using System.Text;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Behaviors;

/// <summary>
/// Entry behavior for tracking numbers: upper-cases the text, lets only "APX-" followed by up to 8 digits through
/// (typing digits first adds the prefix), and marks the field invalid (red text) until it is complete.
/// <see cref="IsValid"/> is OneWayToSource-bound to the ViewModel so Save / Add can use it.
/// </summary>
public sealed class TrackingNumberBehavior : Behavior<Entry>
{
    public static readonly BindableProperty IsValidProperty = BindableProperty.Create(
        nameof(IsValid), typeof(bool), typeof(TrackingNumberBehavior), false, BindingMode.OneWayToSource);

    private Entry? entry;

    public bool IsValid
    {
        get => (bool)GetValue(IsValidProperty);
        set => SetValue(IsValidProperty, value);
    }

    protected override void OnAttachedTo(Entry bindable)
    {
        base.OnAttachedTo(bindable);
        entry = bindable;
        bindable.TextChanged += OnTextChanged;
        bindable.BindingContextChanged += OnBindingContextChanged;
        BindingContext = bindable.BindingContext;
        Validate(bindable.Text);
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
        if (entry is null)
        {
            return;
        }

        var filtered = Filter(e.NewTextValue);
        if (filtered != (e.NewTextValue ?? string.Empty))
        {
            entry.Text = filtered; // raises TextChanged again with the filtered text
            // Put the cursor back at the end, so the next typed character lands after the inserted prefix.
            var target = entry;
            target.Dispatcher.Dispatch(() => target.CursorPosition = target.Text?.Length ?? 0);
            return;
        }

        Validate(filtered);
    }

    /// <summary>Keeps the longest valid beginning of APX-########, upper-cased.</summary>
    public static string Filter(string? text)
    {
        var input = (text ?? string.Empty).ToUpperInvariant().Replace(" ", string.Empty, StringComparison.Ordinal);
        if (input.Length > 0 && char.IsDigit(input[0]))
        {
            input = TrackingNumbers.Prefix + input;
        }

        var result = new StringBuilder(TrackingNumbers.Length);
        foreach (var c in input)
        {
            if (result.Length >= TrackingNumbers.Length)
            {
                break;
            }

            var position = result.Length;
            var accepted = position < TrackingNumbers.Prefix.Length ? c == TrackingNumbers.Prefix[position] : char.IsDigit(c);
            if (accepted)
            {
                result.Append(c);
            }
        }

        return result.ToString();
    }

    private void Validate(string? text)
    {
        var valid = TrackingNumbers.IsValid(text);
        IsValid = valid;
        if (entry is null)
        {
            return;
        }

        var empty = string.IsNullOrEmpty(text);
        if (valid || empty)
        {
            entry.ClearValue(InputView.TextColorProperty); // back to the themed style
        }
        else
        {
            entry.TextColor = ErrorColor();
        }
    }

    private static Color ErrorColor() =>
        Application.Current?.Resources.TryGetValue("ErrorText", out var value) == true && value is Color color ? color : Colors.Red;
}
