using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class NotificationsPage : ContentPage
{
    private readonly NotificationsViewModel viewModel;

    public NotificationsPage(NotificationsViewModel viewModel)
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
