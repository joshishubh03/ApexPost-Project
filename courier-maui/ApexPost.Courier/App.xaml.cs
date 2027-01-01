namespace ApexPost.Courier;

/// <summary>
/// Legacy: <c>MainPage = new NavigationPage(new DeliveriesPage());</c>. In .NET MAUI the first page is returned from
/// <see cref="CreateWindow"/>, and the Shell (with its pages) comes from the DI container.
/// </summary>
public partial class App : Application
{
    private readonly AppShell shell;

    public App(AppShell shell)
    {
        InitializeComponent();
        this.shell = shell;
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(shell) { Title = "ApexPost Courier" };
}
