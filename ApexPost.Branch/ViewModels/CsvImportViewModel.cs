using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// UC5 CSV bulk import. Pick a .csv (FilePicker with a filter per platform), preview valid and invalid rows in a
/// grouped list with the reason for each, then create the valid rows through the API one by one with progress and
/// Cancel (CancellationToken). Each 400 or 409 is shown against its row; offline, rows are queued in the outbox. Continue-or-stop and the row limit are
/// Settings (decision D5).
/// </summary>
public sealed partial class CsvImportViewModel(AppServices services) : ViewModelBase(services)
{
    private static readonly FilePickerFileType CsvFileType = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.Android] = ["text/csv", "text/comma-separated-values", "application/csv", "text/plain"],
        [DevicePlatform.WinUI] = [".csv"],
        [DevicePlatform.iOS] = ["public.comma-separated-values-text"],
        [DevicePlatform.MacCatalyst] = ["public.comma-separated-values-text"]
    });

    private List<CsvRowItem> validRows = [];

    public ObservableCollection<CsvRowGroup> Groups { get; } = [];

    [ObservableProperty]
    public partial string? FileName { get; private set; }

    [ObservableProperty]
    public partial string? FileError { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    public partial int ValidCount { get; private set; }

    [ObservableProperty]
    public partial int InvalidCount { get; private set; }

    [ObservableProperty]
    public partial int Processed { get; private set; }

    [ObservableProperty]
    public partial int Total { get; private set; }

    [ObservableProperty]
    public partial int CreatedCount { get; private set; }

    [ObservableProperty]
    public partial int RejectedCount { get; private set; }

    [ObservableProperty]
    public partial double Progress { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PickFileCommand))]
    public partial bool IsImporting { get; private set; }

    [ObservableProperty]
    public partial string? ResultText { get; private set; }

    public bool StopOnFirstError => Services.Settings.CsvStopOnFirstError;

    public int MaxRows => Services.Settings.CsvMaxRows;

    private bool CanPick() => !IsImporting;

    [RelayCommand(CanExecute = nameof(CanPick), AllowConcurrentExecutions = false)]
    private async Task PickFileAsync()
    {
        FileError = null;
        ResultText = null;
        FileResult? file;
        try
        {
            file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Choose a shipments CSV file", FileTypes = CsvFileType });
        }
        catch (Exception exception)
        {
            FileError = $"The file picker could not open: {exception.Message}";
            return;
        }

        if (file is null)
        {
            return; // cancelled
        }

        if (!file.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            FileError = $"\"{file.FileName}\" is not a .csv file.";
            return;
        }

        string text;
        await using (var stream = await file.OpenReadAsync())
        using (var reader = new StreamReader(stream))
        {
            text = await reader.ReadToEndAsync();
        }

        FileName = file.FileName;
        ShowPreview(CsvShipmentParser.Parse(text, MaxRows));
    }

    private void ShowPreview(CsvParseResult result)
    {
        Groups.Clear();
        Processed = 0;
        CreatedCount = 0;
        RejectedCount = 0;
        Progress = 0;
        FileError = result.FileError;

        var items = result.Rows.Select(row => new CsvRowItem
        {
            LineNumber = row.LineNumber,
            TrackingNumber = row.TrackingNumber.Length == 0 ? "(no tracking number)" : row.TrackingNumber,
            Summary = $"{row.RecipientName} · {row.City} · {row.WeightText} kg",
            Draft = row.Draft,
            State = row.Draft is null ? CsvRowState.Invalid : CsvRowState.Ready,
            Message = row.Error
        }).ToList();

        validRows = items.Where(item => item.State == CsvRowState.Ready).ToList();
        var invalid = items.Where(item => item.State == CsvRowState.Invalid).ToList();
        ValidCount = validRows.Count;
        InvalidCount = invalid.Count;
        Total = validRows.Count;

        if (validRows.Count > 0)
        {
            Groups.Add(new CsvRowGroup("Valid – will be sent", validRows));
        }

        if (invalid.Count > 0)
        {
            Groups.Add(new CsvRowGroup("Invalid – not sent", invalid));
        }
    }

    private bool CanImport() => ValidCount > 0;

    /// <summary>
    /// Sends the valid rows one at a time. No concurrent runs (a second tap can't create duplicates); the generated
    /// ImportCancelCommand cancels the token, and the rows not sent are marked Skipped.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanImport), AllowConcurrentExecutions = false, IncludeCancelCommand = true)]
    private async Task ImportAsync(CancellationToken cancellationToken)
    {
        var rows = validRows.Where(row => row.State is CsvRowState.Ready or CsvRowState.Skipped or CsvRowState.Failed).ToList();
        if (rows.Count == 0)
        {
            ResultText = "Nothing left to send. Pick the file again to retry.";
            return;
        }

        IsImporting = true;
        ErrorMessage = null;
        Total = rows.Count;
        Processed = 0;
        CreatedCount = 0;
        RejectedCount = 0;
        Progress = 0;
        foreach (var row in rows)
        {
            row.State = CsvRowState.Ready;
        }

        var stoppedReason = string.Empty;
        var queued = 0;
        try
        {
            foreach (var row in rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                row.State = CsvRowState.Importing;
                row.Message = null;
                var failed = false;
                try
                {
                    var created = await Services.Offline.ImportShipmentAsync(row.Draft!, cancellationToken);
                    row.State = created.IsPendingSync ? CsvRowState.Queued : CsvRowState.Created;
                    if (created.IsPendingSync)
                    {
                        queued++;
                    }
                    else
                    {
                        CreatedCount++;
                    }
                }
                catch (DataServiceException exception) when (exception.Kind == DataErrorKind.SessionExpired)
                {
                    row.State = CsvRowState.Skipped;
                    Services.Session.End(DataServiceException.Messages.SessionExpired);
                    return;
                }
                catch (DataServiceException exception)
                {
                    failed = true;
                    RejectedCount++;
                    (row.State, row.Message) = exception.Kind switch
                    {
                        DataErrorKind.Validation => (CsvRowState.Rejected, FieldErrorText(exception)),
                        DataErrorKind.Conflict => (CsvRowState.Conflict, exception.Message),
                        _ => (CsvRowState.Failed, exception.Message)
                    };

                    if (exception.Kind == DataErrorKind.Network)
                    {
                        stoppedReason = "Stopped: the API can't be reached.";
                    }
                }

                Processed++;
                Progress = (double)Processed / Total;

                if (stoppedReason.Length > 0 || (failed && StopOnFirstError))
                {
                    if (stoppedReason.Length == 0)
                    {
                        stoppedReason = $"Stopped at line {row.LineNumber} (Settings: stop at the first error).";
                    }

                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            stoppedReason = "Cancelled.";
        }
        finally
        {
            foreach (var row in rows.Where(row => row.State is CsvRowState.Ready or CsvRowState.Importing))
            {
                row.State = CsvRowState.Skipped;
                row.Message = "Not sent.";
            }

            IsImporting = false;
        }

        var queuedText = queued > 0 ? $"{queued} saved on this phone and waiting to send, " : string.Empty;
        ResultText = $"{CreatedCount} created, {queuedText}{RejectedCount} rejected by the API, {InvalidCount} invalid in the file. {stoppedReason}".Trim();
    }

    private static string FieldErrorText(DataServiceException exception) =>
        exception.FieldErrors.Count == 0
            ? exception.Message
            : string.Join(" ", exception.FieldErrors.SelectMany(pair => pair.Value));
}
