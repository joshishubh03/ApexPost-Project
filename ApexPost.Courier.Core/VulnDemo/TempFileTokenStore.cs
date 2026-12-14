using ApexPost.Courier.Core.Auth;

namespace ApexPost.Courier.Core.VulnDemo;

/// <summary>
/// WEEK 6 A2 DEMO (branch week6-vuln-demo only, never merged). DELIBERATELY VULNERABLE: insecure storage.
/// The access token is written in plain text to the shared temp folder, where any process of the same user (and,
/// on some systems, other users) can read it, and it survives sign-out if the delete fails.
/// </summary>
public sealed class TempFileTokenStore : ITokenStore
{
    private static readonly string TokenFile = Path.Combine(Path.GetTempPath(), "apexpost-courier-token.txt");

    public async Task<string?> GetAccessTokenAsync() =>
        File.Exists(TokenFile) ? await File.ReadAllTextAsync(TokenFile) : null;

    public Task SaveAccessTokenAsync(string accessToken) => File.WriteAllTextAsync(TokenFile, accessToken);

    public Task ClearAsync()
    {
        File.Delete(TokenFile);
        return Task.CompletedTask;
    }
}
