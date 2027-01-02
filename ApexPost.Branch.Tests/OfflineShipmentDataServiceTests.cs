using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;
using ApexPost.Branch.Services;

namespace ApexPost.BranchTests;

public sealed class OfflineShipmentDataServiceTests
{
    private const string Number = "APX-10000001";
    private const string FullPhone = "+15550100999";

    private readonly FakeShipmentCache cache = new();
    private readonly FakeOutboxRepository outbox = new();
    private readonly FakeApiService api = new();
    private readonly OfflineShipmentDataService service;
    private bool online = true;

    public OfflineShipmentDataServiceTests() =>
        service = new OfflineShipmentDataService(api, cache, new FakeMeta(), new OutboxService(outbox), () => online);

    private static ShipmentDraft Draft(string phone) => new()
    {
        TrackingNumber = Number, WeightKg = 2m, RecipientName = "New name", RecipientPhone = phone, RecipientAddress = "4 Pine", City = "Pune"
    };

    [Fact]
    public async Task An_edit_from_the_masked_cache_sends_the_servers_phone_number()
    {
        await service.UpdateShipmentAsync(Number, Draft(PhoneMask.Mask(FullPhone)));

        Assert.Equal(FullPhone, api.Updated!.RecipientPhone);
        Assert.Equal("New name", api.Updated.RecipientName);
    }

    [Fact]
    public async Task A_half_edited_masked_phone_number_is_refused()
    {
        var exception = await Assert.ThrowsAsync<DataServiceException>(() => service.UpdateShipmentAsync(Number, Draft("••••••1234")));

        Assert.Equal(DataErrorKind.Validation, exception.Kind);
        Assert.Contains("recipientphone", exception.FieldErrors.Keys);
        Assert.Null(api.Updated);
    }

    [Fact]
    public async Task An_import_row_goes_straight_to_the_api_when_online()
    {
        var created = await service.ImportShipmentAsync(Draft(FullPhone));

        Assert.False(created.IsPendingSync);
        Assert.Equal(1, api.Creates);
        Assert.Empty(outbox.GetAll());
        Assert.NotNull(cache.Get(Number));
    }

    [Fact]
    public async Task An_import_row_shows_the_apis_409()
    {
        api.CreateError = new DataServiceException(DataErrorKind.Conflict, "Exists");

        var exception = await Assert.ThrowsAsync<DataServiceException>(() => service.ImportShipmentAsync(Draft(FullPhone)));

        Assert.Equal(DataErrorKind.Conflict, exception.Kind);
        Assert.Empty(outbox.GetAll());
    }

    [Fact]
    public async Task An_import_row_is_queued_when_offline()
    {
        online = false;

        var created = await service.ImportShipmentAsync(Draft(FullPhone));

        Assert.True(created.IsPendingSync);
        Assert.Equal(0, api.Creates);
        Assert.Single(outbox.GetAll());
    }

    private sealed class FakeApiService : IShipmentDataService
    {
        public ShipmentDraft? Updated { get; private set; }

        public int Creates { get; private set; }

        public DataServiceException? CreateError { get; set; }

        public string SourceName => "fake";

        public event EventHandler? ShipmentsChanged
        {
            add { }
            remove { }
        }

        public Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(new Shipment { TrackingNumber = trackingNumber, RecipientPhone = FullPhone });

        public Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default)
        {
            Updated = draft;
            return Task.FromResult(new Shipment { TrackingNumber = trackingNumber, RecipientPhone = draft.RecipientPhone });
        }

        public Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default)
        {
            if (CreateError is not null)
            {
                throw CreateError;
            }

            Creates++;
            return Task.FromResult(new Shipment { TrackingNumber = draft.TrackingNumber, RecipientPhone = draft.RecipientPhone });
        }

        public Task<SignedInUser> SignInAsync(string userName, string password, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public void SignOut() => throw new NotSupportedException();

        public Task<DashboardStats> GetDashboardStatsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<ScanEntry>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public void InvalidateSessionForTesting() => throw new NotSupportedException();
    }
}
