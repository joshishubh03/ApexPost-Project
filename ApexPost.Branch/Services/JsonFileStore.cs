using System.Text.Json;

namespace ApexPost.Branch.Services;

/// <summary>
/// A list of records kept in one JSON file under FileSystem.AppDataDirectory (private to the app; removed when the app
/// is uninstalled). Loaded on first use; every change rewrites the file. Small lists only.
/// </summary>
public sealed class JsonFileStore<T>(string fileName)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly SemaphoreSlim gate = new(1, 1);
    private List<T>? items;

    public string FilePath { get; } = Path.Combine(FileSystem.Current.AppDataDirectory, fileName);

    public async Task<IReadOnlyList<T>> GetAllAsync()
    {
        await gate.WaitAsync();
        try
        {
            return [.. await LoadAsync()];
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Changes the list under the lock and saves it.</summary>
    public async Task UpdateAsync(Action<List<T>> change)
    {
        await gate.WaitAsync();
        try
        {
            var list = await LoadAsync();
            change(list);
            await using var stream = File.Create(FilePath);
            await JsonSerializer.SerializeAsync(stream, list, Options);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<List<T>> LoadAsync()
    {
        if (items is not null)
        {
            return items;
        }

        if (!File.Exists(FilePath))
        {
            return items = [];
        }

        try
        {
            await using var stream = File.OpenRead(FilePath);
            items = await JsonSerializer.DeserializeAsync<List<T>>(stream, Options) ?? [];
        }
        catch (JsonException)
        {
            // A damaged file must not stop the app; start again with an empty list.
            items = [];
        }

        return items;
    }
}
