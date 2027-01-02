using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class ShipmentsPage : ContentPage
{
    private readonly ShipmentsViewModel viewModel;

    public ShipmentsPage(ShipmentsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
    }

    // Week 10 (OF7): the Couchbase listeners live only while the page is on screen.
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
