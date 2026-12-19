using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Pages;

/// <summary>Stage 2 page. The code-behind only builds the page and sets the binding contexts.</summary>
public partial class RunSheetRelayCommandPage : ContentPage
{
    public RunSheetRelayCommandPage(RunSheetRelayCommandViewModel viewModel, ThemeViewModel theme)
    {
        InitializeComponent();
        ThemeSwitch.BindingContext = theme;
        BindingContext = viewModel;
    }
}
