namespace ApexPost.Courier.Services;

/// <summary>
/// Legacy: Xamarin.Essentials Share in the Android project. Now the .NET MAUI Share API. The folder the file is written
/// to is platform specific (partial member in Platforms/).
/// </summary>
public sealed partial class FileShareService(IShare share) : IFileShareService
{
    public async Task ShareTextFileAsync(string fileName, string content)
    {
        var path = Path.Combine(ShareFolder, fileName);
        await File.WriteAllTextAsync(path, content);

        await share.RequestAsync(new ShareFileRequest
        {
            Title = "Share delivery summary",
            File = new ShareFile(path, "text/plain")
        });
    }

    private static partial string ShareFolder { get; }
}
