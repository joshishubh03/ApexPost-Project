namespace ApexPost.Branch.Services;

/// <summary>
/// The objects every ViewModel needs, created once in <see cref="App"/> and passed through constructors
/// (no DI container).
/// </summary>
public sealed class AppServices(IShipmentDataService data, AppSession session, ThemeManager themes)
{
    public IShipmentDataService Data { get; } = data;

    public AppSession Session { get; } = session;

    public ThemeManager Themes { get; } = themes;
}
