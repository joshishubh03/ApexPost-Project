namespace ApexPost.Branch;

// Stand-ins for the few .NET MAUI types the linked files use.

internal static class MainThread
{
    public static void BeginInvokeOnMainThread(Action action) => action();
}

public interface ISecureStorage
{
    Task<string?> GetAsync(string key);

    Task SetAsync(string key, string value);
}

internal static class SecureStorage
{
    public static ISecureStorage Default { get; } = new InMemorySecureStorage();

    private sealed class InMemorySecureStorage : ISecureStorage
    {
        private readonly Dictionary<string, string> values = [];

        public Task<string?> GetAsync(string key) => Task.FromResult(values.GetValueOrDefault(key));

        public Task SetAsync(string key, string value)
        {
            values[key] = value;
            return Task.CompletedTask;
        }
    }
}
