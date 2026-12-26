using System.Windows.Input;

namespace ApexPost.Branch.Controls;

/// <summary>Message banner: Message (hidden when empty), ShowRetry, RetryCommand and ActionText are BindableProperties.</summary>
public partial class MessageBanner : ContentView
{
    public static readonly BindableProperty MessageProperty = BindableProperty.Create(
        nameof(Message), typeof(string), typeof(MessageBanner), null,
        propertyChanged: (bindable, _, _) => ((MessageBanner)bindable).Refresh());

    public static readonly BindableProperty ShowRetryProperty = BindableProperty.Create(
        nameof(ShowRetry), typeof(bool), typeof(MessageBanner), false,
        propertyChanged: (bindable, _, _) => ((MessageBanner)bindable).Refresh());

    public static readonly BindableProperty RetryCommandProperty = BindableProperty.Create(
        nameof(RetryCommand), typeof(ICommand), typeof(MessageBanner), null,
        propertyChanged: (bindable, _, newValue) => ((MessageBanner)bindable).RetryButton.Command = (ICommand?)newValue);

    public static readonly BindableProperty ActionTextProperty = BindableProperty.Create(
        nameof(ActionText), typeof(string), typeof(MessageBanner), "Retry",
        propertyChanged: (bindable, _, newValue) => ((MessageBanner)bindable).RetryButton.Text = (string)newValue);

    public MessageBanner()
    {
        InitializeComponent();
        Refresh();
    }

    public string? Message { get => (string?)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }

    public bool ShowRetry { get => (bool)GetValue(ShowRetryProperty); set => SetValue(ShowRetryProperty, value); }

    public ICommand? RetryCommand { get => (ICommand?)GetValue(RetryCommandProperty); set => SetValue(RetryCommandProperty, value); }

    /// <summary>The action button's text ("Retry" by default, "Open settings" for permission messages).</summary>
    public string ActionText { get => (string)GetValue(ActionTextProperty); set => SetValue(ActionTextProperty, value); }

    // Purely visual.
    private void Refresh()
    {
        MessageLabel.Text = Message;
        RetryButton.IsVisible = ShowRetry;
        IsVisible = !string.IsNullOrWhiteSpace(Message);
    }
}
