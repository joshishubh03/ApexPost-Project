using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Pages;

/// <summary>Stage 1 page. The code-behind only builds the page and sets the binding contexts.</summary>
public partial class RunSheetCommandPage : ContentPage
{
    public RunSheetCommandPage(RunSheetCommandViewModel viewModel, ThemeViewModel theme)
    {
        InitializeComponent();
        ThemeSwitch.BindingContext = theme;
        BindingContext = viewModel;
    }
}
