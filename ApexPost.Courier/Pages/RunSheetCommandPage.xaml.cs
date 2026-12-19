using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Pages;

/// <summary>Stage 1 page. The code-behind only builds the page and sets its BindingContext.</summary>
public partial class RunSheetCommandPage : ContentPage
{
    public RunSheetCommandPage(RunSheetCommandViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
