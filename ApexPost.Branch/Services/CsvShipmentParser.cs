using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>One data row of the import file after the checks on the device.</summary>
public sealed class ParsedCsvRow
{
    public int LineNumber { get; init; }

    public string TrackingNumber { get; init; } = string.Empty;

    public string RecipientName { get; init; } = string.Empty;

    public string City { get; init; } = string.Empty;

    public string WeightText { get; init; } = string.Empty;

    /// <summary>Null when the row is invalid.</summary>
    public ShipmentDraft? Draft { get; init; }

    /// <summary>Why the row is invalid; null when it is valid.</summary>
    public string? Error { get; init; }
}

public sealed class CsvParseResult
{
    public IReadOnlyList<ParsedCsvRow> Rows { get; init; } = [];

    /// <summary>A problem with the whole file (no header, too many rows); the rows are then empty.</summary>
    public string? FileError { get; init; }
}

/// <summary>
/// Reads the shipments CSV for UC5. Expected header (any order, any case):
/// trackingNumber,weightKg,recipientName,recipientPhone,recipientAddress,city.
/// The device checks only what it can know for sure (columns, required values, tracking number format, weight is a
/// number, duplicates inside the file). The API stays the judge of everything else (weight range, phone format,
/// existing tracking numbers) and its 400 / 409 answers are shown per row after the import.
/// </summary>
public static class CsvShipmentParser
{
    public static readonly string[] Columns = ["trackingnumber", "weightkg", "recipientname", "recipientphone", "recipientaddress", "city"];

    public static CsvParseResult Parse(string text, int maxRows)
    {
        var records = CsvText.Parse(text.TrimStart('\uFEFF'));
        if (records.Count == 0)
        {
            return new CsvParseResult { FileError = "The file is empty." };
        }

        var header = records[0].Select(name => name.Trim().ToLowerInvariant()).ToList();
        var missing = Columns.Where(column => !header.Contains(column)).ToList();
        if (missing.Count > 0)
        {
            return new CsvParseResult { FileError = $"The header row is missing: {string.Join(", ", missing)}. Expected: trackingNumber,weightKg,recipientName,recipientPhone,recipientAddress,city." };
        }

        var dataRows = records.Count - 1;
        if (dataRows > maxRows)
        {
            return new CsvParseResult { FileError = $"The file has {dataRows} rows; the limit is {maxRows} (Settings). Split it into smaller files." };
        }

        var index = Columns.ToDictionary(column => column, column => header.IndexOf(column));
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<ParsedCsvRow>();

        for (var i = 1; i < records.Count; i++)
        {
            var record = records[i];
            var line = i + 1;
            string Field(string column) => index[column] < record.Count ? record[index[column]].Trim() : string.Empty;

            var tracking = Field("trackingnumber").ToUpperInvariant();
            var weightText = Field("weightkg");
            var name = Field("recipientname");
            var phone = Field("recipientphone");
            var address = Field("recipientaddress");
            var city = Field("city");

            string? error = null;
            decimal weight = 0;
            if (record.Count < header.Count)
            {
                error = $"Only {record.Count} of {header.Count} columns.";
            }
            else if (!TrackingNumbers.IsValid(tracking))
            {
                error = $"Tracking number \"{tracking}\" must be APX- followed by 8 digits.";
            }
            else if (!decimal.TryParse(weightText, NumberStyles.Number, CultureInfo.InvariantCulture, out weight))
            {
                error = $"Weight \"{weightText}\" is not a number.";
            }
            else if (name.Length == 0 || phone.Length == 0 || address.Length == 0 || city.Length == 0)
            {
                error = "Recipient name, phone, address and city are all required.";
            }
            else if (seen.TryGetValue(tracking, out var firstLine))
            {
                error = $"Duplicate of line {firstLine} in this file.";
            }

            if (error is null)
            {
                seen[tracking] = line;
            }

            rows.Add(new ParsedCsvRow
            {
                LineNumber = line,
                TrackingNumber = tracking,
                RecipientName = name,
                City = city,
                WeightText = weightText,
                Error = error,
                Draft = error is null
                    ? new ShipmentDraft
                    {
                        TrackingNumber = tracking,
                        WeightKg = weight,
                        RecipientName = name,
                        RecipientPhone = phone,
                        RecipientAddress = address,
                        City = city
                    }
                    : null
            });
        }

        return new CsvParseResult { Rows = rows };
    }
}
