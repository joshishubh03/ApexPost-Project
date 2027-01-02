namespace ApexPost.Courier.Services;

/// <summary>Shows a short native message. Same interface as the legacy app; now registered in MauiProgram.</summary>
public interface IToastService
{
    void Show(string message);
}
