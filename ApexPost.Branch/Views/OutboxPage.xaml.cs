using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class OutboxPage : ContentPage
{
    private readonly OutboxViewModel viewModel;

    public OutboxPage(OutboxViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
    }

    // OF7: the change listener lives only while the page is on screen.
    protected override void OnAppearing()
    {
        base.OnAppearing();
        viewModel.Start();
    }

    protected override void OnDisappearing()
    {
        viewModel.Stop();
        base.OnDisappearing();
    }
}
