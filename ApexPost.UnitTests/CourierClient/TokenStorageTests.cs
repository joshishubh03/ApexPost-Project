using ApexPost.Courier.Core.Auth;

namespace ApexPost.UnitTests.CourierClient;

/// <summary>
/// Week 6 A2 regression tests for insecure storage. The shared courier code (also used by the console harness and the
/// tests) may hold the access token in memory only; the persistent store lives in the MAUI app and uses SecureStorage
/// (Android Keystore / Windows DPAPI). A plain-text file or Preferences store added here fails these tests.
/// </summary>
public sealed class TokenStorageTests
{
    [Fact]
    public void The_only_token_store_in_shared_code_is_the_in_memory_one()
    {
        var stores = typeof(ITokenStore).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(ITokenStore).IsAssignableFrom(type))
            .Select(type => type.FullName)
            .ToList();

        Assert.Equal(typeof(InMemoryTokenStore).FullName, Assert.Single(stores));
    }

    [Fact]
    public async Task The_in_memory_store_forgets_the_token_on_clear()
    {
        var store = new InMemoryTokenStore();
        await store.SaveAccessTokenAsync("header.payload.signature");

        await store.ClearAsync();

        Assert.Null(await store.GetAccessTokenAsync());
    }
}
