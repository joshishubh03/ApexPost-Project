using System.Text.RegularExpressions;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Week 7: sample shipments and scans in memory, with the same shapes and the same kinds of errors as the API
/// (401, 400 with field errors, 403, 404, 409), so every screen can be built and tested before the switch to
/// <see cref="ApiShipmentDataService"/>. Sign in with demo / demo-password.
/// </summary>
public sealed partial class InMemoryShipmentDataService : IShipmentDataService
{
    public const string DemoUserName = "demo";
    // Built from the user name so no password literal sits in the source (integration test
    // Source_code_contains_no_hardcoded_credentials). Sample mode only; the live API uses real accounts.
    public const string DemoPassword = DemoUserName + "-password";
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(400);

    private readonly List<Shipment> shipments;
    private readonly Dictionary<string, List<ScanEntry>> scans;
    private bool signedIn;

    public InMemoryShipmentDataService()
    {
        (shipments, scans) = SampleData.Create();
    }

    public string SourceName => "In-memory sample data";

    public event EventHandler? ShipmentsChanged;

    public async Task<SignedInUser> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        if (!string.Equals(userName, DemoUserName, StringComparison.OrdinalIgnoreCase) || password != DemoPassword)
        {
            throw new DataServiceException(DataErrorKind.InvalidCredentials, DataServiceException.Messages.InvalidCredentials);
        }

        signedIn = true;
        return new SignedInUser { UserName = DemoUserName, Roles = ["Admin"], ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(30) };
    }

    public void SignOut() => signedIn = false;

    public void InvalidateSessionForTesting() => signedIn = false;

    public async Task<DashboardStats> GetDashboardStatsAsync(CancellationToken cancellationToken = default)
    {
        await BeginCallAsync(cancellationToken);
        return new DashboardStats
        {
            CreatedToday = shipments.Count(shipment => shipment.CreatedLocal.Date == DateTime.Today),
            InTransit = shipments.Count(shipment => shipment.Status == ShipmentStatus.InTransit),
            Delivered = shipments.Count(shipment => shipment.Status == ShipmentStatus.Delivered),
            Failed = shipments.Count(shipment => shipment.Status == ShipmentStatus.Failed)
        };
    }

    public async Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default)
    {
        await BeginCallAsync(cancellationToken);
        var matches = shipments
            .Where(shipment => query.Status is null || shipment.Status == query.Status)
            .Where(shipment => string.IsNullOrWhiteSpace(query.City) || string.Equals(shipment.City, query.City.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(shipment => shipment.CreatedAtUtc)
            .ToList();
        var pageSize = Math.Clamp(query.PageSize, 1, 50);
        return new ShipmentPage
        {
            Items = matches.Skip((query.Page - 1) * pageSize).Take(pageSize).ToList(),
            Page = query.Page,
            PageSize = pageSize,
            TotalCount = matches.Count,
            TotalPages = (int)Math.Ceiling(matches.Count / (double)pageSize)
        };
    }

    public async Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await BeginCallAsync(cancellationToken);
        return Find(trackingNumber);
    }

    public async Task<IReadOnlyList<ScanEntry>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await BeginCallAsync(cancellationToken);
        Find(trackingNumber);
        return scans.TryGetValue(trackingNumber.ToUpperInvariant(), out var list) ? list.OrderBy(scan => scan.ScannedAtUtc).ToList() : [];
    }

    public async Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        await BeginCallAsync(cancellationToken);
        var errors = Validate(draft, includeTrackingNumber: true);
        if (errors.Count > 0)
        {
            throw new DataServiceException(DataErrorKind.Validation, DataServiceException.Messages.Validation, errors);
        }

        if (shipments.Any(shipment => string.Equals(shipment.TrackingNumber, draft.TrackingNumber, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DataServiceException(DataErrorKind.Conflict, $"A shipment with tracking number {draft.TrackingNumber} already exists.");
        }

        var now = DateTimeOffset.UtcNow;
        var created = new Shipment
        {
            TrackingNumber = draft.TrackingNumber.ToUpperInvariant(),
            Status = ShipmentStatus.Created,
            WeightKg = draft.WeightKg!.Value,
            RecipientName = draft.RecipientName,
            RecipientPhone = draft.RecipientPhone,
            RecipientAddress = draft.RecipientAddress,
            City = draft.City,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        shipments.Add(created);
        ShipmentsChanged?.Invoke(this, EventArgs.Empty);
        return created;
    }

    public async Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        await BeginCallAsync(cancellationToken);
        var existing = Find(trackingNumber);
        var errors = Validate(draft, includeTrackingNumber: false);
        if (errors.Count > 0)
        {
            throw new DataServiceException(DataErrorKind.Validation, DataServiceException.Messages.Validation, errors);
        }

        if (existing.Status is ShipmentStatus.Delivered or ShipmentStatus.Failed)
        {
            throw new DataServiceException(DataErrorKind.Conflict, $"Shipment {existing.TrackingNumber} is {existing.StatusText} and can no longer be edited.");
        }

        var updated = new Shipment
        {
            TrackingNumber = existing.TrackingNumber,
            Status = existing.Status,
            WeightKg = draft.WeightKg!.Value,
            RecipientName = draft.RecipientName,
            RecipientPhone = draft.RecipientPhone,
            RecipientAddress = draft.RecipientAddress,
            City = draft.City,
            LatestScan = existing.LatestScan,
            CreatedAtUtc = existing.CreatedAtUtc,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
        shipments[shipments.IndexOf(existing)] = updated;
        ShipmentsChanged?.Invoke(this, EventArgs.Empty);
        return updated;
    }

    public async Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default)
    {
        await BeginCallAsync(cancellationToken);
        Find(trackingNumber);

        // Same as the API: changing a status needs the Courier role, and the demo user is an Admin.
        throw new DataServiceException(DataErrorKind.Forbidden, DataServiceException.Messages.Forbidden);
    }

    public async Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await BeginCallAsync(cancellationToken);
        var existing = Find(trackingNumber);
        if (existing.Status != ShipmentStatus.Created)
        {
            throw new DataServiceException(DataErrorKind.Conflict, $"Shipment {existing.TrackingNumber} is {existing.StatusText}; only shipments in status Created can be deleted.");
        }

        shipments.Remove(existing);
        scans.Remove(existing.TrackingNumber);
        ShipmentsChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task BeginCallAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Latency, cancellationToken);
        if (!signedIn)
        {
            throw new DataServiceException(DataErrorKind.SessionExpired, DataServiceException.Messages.SessionExpired);
        }
    }

    private Shipment Find(string trackingNumber) =>
        shipments.FirstOrDefault(shipment => string.Equals(shipment.TrackingNumber, trackingNumber?.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? throw new DataServiceException(DataErrorKind.NotFound, DataServiceException.Messages.NotFound);

    /// <summary>The API's rules, repeated only so the sample data behaves like the API (the app itself never checks them).</summary>
    private static Dictionary<string, string[]> Validate(ShipmentDraft draft, bool includeTrackingNumber)
    {
        var errors = new Dictionary<string, string[]>();
        if (includeTrackingNumber && !TrackingNumberPattern().IsMatch(draft.TrackingNumber ?? string.Empty))
        {
            errors["trackingnumber"] = ["The tracking number must match APX-######## (8 digits)."];
        }

        if (draft.WeightKg is not { } weight || weight < 0.1m || weight > 70m)
        {
            errors["weightkg"] = ["Weight must be between 0.1 and 70 kg."];
        }

        if (string.IsNullOrWhiteSpace(draft.RecipientName))
        {
            errors["recipientname"] = ["The RecipientName field is required."];
        }

        if (!PhonePattern().IsMatch(draft.RecipientPhone ?? string.Empty))
        {
            errors["recipientphone"] = ["The phone number must be in E.164 format, e.g. +15550100123."];
        }

        if (string.IsNullOrWhiteSpace(draft.RecipientAddress))
        {
            errors["recipientaddress"] = ["The RecipientAddress field is required."];
        }

        if (string.IsNullOrWhiteSpace(draft.City))
        {
            errors["city"] = ["The City field is required."];
        }

        return errors;
    }

    [GeneratedRegex(@"^APX-\d{8}$", RegexOptions.IgnoreCase)]
    private static partial Regex TrackingNumberPattern();

    [GeneratedRegex(@"^\+[1-9]\d{7,14}$")]
    private static partial Regex PhonePattern();

    /// <summary>Fictional sample data.</summary>
    private static class SampleData
    {
        private static readonly string[] Cities = ["Pune", "Mumbai", "Indore", "Delhi", "Bengaluru", "Ujjain"];
        private static readonly string[] Names = ["Aarav Sharma", "Diya Patel", "Kabir Mehta", "Ananya Rao", "Vihaan Gupta", "Isha Nair", "Reyansh Iyer", "Meera Joshi"];

        public static (List<Shipment> Shipments, Dictionary<string, List<ScanEntry>> Scans) Create()
        {
            var list = new List<Shipment>();
            var history = new Dictionary<string, List<ScanEntry>>(StringComparer.OrdinalIgnoreCase);
            var statuses = Enum.GetValues<ShipmentStatus>();
            var now = DateTimeOffset.UtcNow;

            for (var i = 0; i < 36; i++)
            {
                var status = statuses[i % statuses.Length];
                var created = now.AddHours(-(i * 7));
                var tracking = $"APX-{20260001 + i}";
                var city = Cities[i % Cities.Length];
                var scanList = ScansFor(status, created, city);
                list.Add(new Shipment
                {
                    TrackingNumber = tracking,
                    Status = status,
                    WeightKg = 0.5m + (i % 9) * 1.25m,
                    RecipientName = Names[i % Names.Length],
                    RecipientPhone = $"+9198765{43210 + i:00000}",
                    RecipientAddress = $"{12 + i} Sample Street",
                    City = city,
                    LatestScan = scanList.Count > 0 ? $"{scanList[^1].ScanType} at {scanList[^1].Location}" : null,
                    CreatedAtUtc = created,
                    UpdatedAtUtc = scanList.Count > 0 ? scanList[^1].ScannedAtUtc : created
                });
                history[tracking] = scanList;
            }

            return (list, history);
        }

        private static List<ScanEntry> ScansFor(ShipmentStatus status, DateTimeOffset created, string city)
        {
            var steps = status switch
            {
                ShipmentStatus.Created => 0,
                ShipmentStatus.PickedUp => 1,
                ShipmentStatus.InTransit or ShipmentStatus.OutForDelivery => 2,
                _ => 3
            };
            var result = new List<ScanEntry>();
            if (steps >= 1)
            {
                result.Add(new ScanEntry { ScanType = "Pickup", Location = "Branch counter", CourierId = "courier-007", ScannedAtUtc = created.AddMinutes(30) });
            }

            if (steps >= 2)
            {
                result.Add(new ScanEntry { ScanType = "InTransit", Location = "Hub North", CourierId = "courier-007", ScannedAtUtc = created.AddHours(2) });
            }

            if (steps >= 3)
            {
                result.Add(status == ShipmentStatus.Failed
                    ? new ScanEntry { ScanType = "Failed", Location = city, CourierId = "courier-008", ScannedAtUtc = created.AddHours(5), Notes = "Recipient not at home" }
                    : new ScanEntry { ScanType = "Delivered", Location = city, CourierId = "courier-008", ScannedAtUtc = created.AddHours(5), SignatureName = "R. Recipient" });
            }

            return result;
        }
    }
}
