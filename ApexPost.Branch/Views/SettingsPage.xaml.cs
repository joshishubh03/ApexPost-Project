using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsViewModel viewModel;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
    }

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
