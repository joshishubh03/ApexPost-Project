using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Raw measurements taken while the app is used (barcode decode time, GPS time and accuracy, photo file size), so
/// the decisions D1-D3 can be based on numbers from this device. Shown in Settings and exported as CSV.
/// </summary>
public sealed class MeasurementLog
{
    private readonly JsonFileStore<MeasurementEntry> store = new("measurements.json");

    /// <summary>Newest first. Changed on the UI thread only.</summary>
    public ObservableCollection<MeasurementEntry> Entries { get; } = [];

    public async Task LoadAsync()
    {
        var all = await store.GetAllAsync();
        MainThread.BeginInvokeOnMainThread(() =>
        {
            Entries.Clear();
            foreach (var entry in all.OrderByDescending(entry => entry.TakenAtLocal))
            {
                Entries.Add(entry);
            }
        });
    }

    public void Add(string kind, string detail)
    {
        var entry = new MeasurementEntry { TakenAtLocal = DateTime.Now, Kind = kind, Detail = detail };
        MainThread.BeginInvokeOnMainThread(() => Entries.Insert(0, entry));
        _ = store.UpdateAsync(list => list.Add(entry));
    }

    public async Task ClearAsync()
    {
        Entries.Clear();
        await store.UpdateAsync(list => list.Clear());
    }

    public string ToCsv()
    {
        var csv = new StringBuilder("time,kind,detail\r\n");
        foreach (var entry in Entries.Reverse())
        {
            csv.Append(entry.TakenAtLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',')
               .Append(CsvText.Quote(entry.Kind)).Append(',')
               .Append(CsvText.Quote(entry.Detail)).Append("\r\n");
        }

        return csv.ToString();
    }
}
