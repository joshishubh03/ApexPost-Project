using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// UC7 end-of-day report: the day's intake records with a summary (count by condition), exported as CSV with the
/// Toolkit FileSaver (the user chooses where the file goes).
/// </summary>
public sealed partial class DayReportViewModel(AppServices services) : ViewModelBase(services)
{
    public ObservableCollection<IntakeRecord> Records { get; } = [];

    public ObservableCollection<ConditionCount> Summary { get; } = [];

    [ObservableProperty]
    public partial DateTime ReportDate { get; set; } = DateTime.Today;

    partial void OnReportDateChanged(DateTime value) => LoadCommand.Execute(null);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    [NotifyPropertyChangedFor(nameof(RecordCountText))]
    public partial int RecordCount { get; private set; }

    public string RecordCountText => RecordCount == 1 ? "1 parcel received" : $"{RecordCount} parcels received";

    [ObservableProperty]
    public partial int WithPhotoCount { get; private set; }

    [ObservableProperty]
    public partial int WithLocationCount { get; private set; }

    [ObservableProperty]
    public partial string? SavedPath { get; private set; }

    [ObservableProperty]
    public partial string? SaveMessage { get; private set; }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        var records = await Services.Intake.GetForDateAsync(ReportDate);
        Records.Clear();
        foreach (var record in records)
        {
            Records.Add(record);
        }

        Summary.Clear();
        foreach (var condition in Enum.GetValues<ParcelCondition>())
        {
            Summary.Add(new ConditionCount(condition, records.Count(record => record.Condition == condition)));
        }

        RecordCount = records.Count;
        WithPhotoCount = records.Count(record => record.HasPhoto);
        WithLocationCount = records.Count(record => record.HasLocation);
        SavedPath = null;
        SaveMessage = null;
    }

    private bool CanExport() => RecordCount > 0;

    [RelayCommand(CanExecute = nameof(CanExport), AllowConcurrentExecutions = false)]
    private async Task ExportAsync(CancellationToken cancellationToken)
    {
        var csv = new StringBuilder("time,trackingNumber,city,condition,latitude,longitude,accuracyMetres,photo,labelScanned,notes\r\n");
        foreach (var record in Records)
        {
            csv.Append(record.ReceivedAtLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',')
               .Append(CsvText.Quote(record.TrackingNumber)).Append(',')
               .Append(CsvText.Quote(record.City)).Append(',')
               .Append(record.Condition).Append(',')
               .Append(record.Latitude?.ToString("0.000000", CultureInfo.InvariantCulture)).Append(',')
               .Append(record.Longitude?.ToString("0.000000", CultureInfo.InvariantCulture)).Append(',')
               .Append(record.AccuracyMetres?.ToString("0", CultureInfo.InvariantCulture)).Append(',')
               .Append(record.HasPhoto ? "yes" : "no").Append(',')
               .Append(record.LabelScanned ? "yes" : "no").Append(',')
               .Append(CsvText.Quote(record.Notes)).Append("\r\n");
        }

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv.ToString()));
        try
        {
            var result = await FileSaver.Default.SaveAsync($"apexpost-intake-{ReportDate:yyyy-MM-dd}.csv", stream, cancellationToken: cancellationToken);
            SavedPath = result.IsSuccessful ? result.FilePath : null;
            SaveMessage = result.IsSuccessful
                ? $"Saved {RecordCount} records."
                : $"Not saved: {result.Exception?.Message ?? "cancelled"}";
        }
        catch (Exception exception)
        {
            SaveMessage = $"Not saved: {exception.Message}";
        }
    }
}
