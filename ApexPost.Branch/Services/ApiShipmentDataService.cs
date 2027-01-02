using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApexPost.Branch.Models;
using ApexPost.Branch.Offline;
using ApexPost.Branch.Security;
using ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>
/// Week 8: the live ApexPost API through the Week 4 typed client (<see cref="ApexPostApiClient"/>). One HttpClient
/// for the whole app. Week 10 (SC1): the token is kept by <see cref="TokenStorageService"/> (SecureStorage) and added
/// to every request by <see cref="AuthTokenHandler"/>. This class also sends outbox entries (partial file
/// ApiShipmentDataService.Outbox.cs). Every API error becomes a <see cref="DataServiceException"/>.
/// </summary>
public sealed partial class ApiShipmentDataService : IShipmentDataService, IOutboxTransport, IDisposable
{
    // POST /api/auth/token is not in the OpenAPI contract the typed client was generated from (it was kept out of
    // the partner contract in Week 6), so sign-in is the one call made with the HttpClient directly. MAUI-DESIGN.md.
    private const string TokenPath = "api/auth/token";
    private const int DashboardPageSize = 50;

    private readonly HttpClient http;
    private readonly ApexPostApiClient client;
    private readonly TokenStorageService tokens;

    public ApiShipmentDataService(Uri baseAddress, TimeSpan timeout, TokenStorageService tokens)
    {
        this.tokens = tokens;
        http = new HttpClient(new AuthTokenHandler(tokens)) { BaseAddress = baseAddress, Timeout = timeout };
        // ReadResponseAsString keeps the error body (ProblemDetails) on ApexPostApiException.Response; without it the
        // typed client streams the body and the field errors (400) and conflict messages (409) are lost.
        client = new ApexPostApiClient(http) { ReadResponseAsString = true };
    }

    public string SourceName => "Live ApexPost API";

    public event EventHandler? ShipmentsChanged;

    public async Task<SignedInUser> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync(TokenPath, new { userName, password }, cancellationToken);
        }
        catch (Exception exception) when (IsNetworkFailure(exception, cancellationToken))
        {
            throw new DataServiceException(DataErrorKind.Network, DataServiceException.Messages.Network, null, exception);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new DataServiceException(DataErrorKind.InvalidCredentials, DataServiceException.Messages.InvalidCredentials);
            }

            if (!response.IsSuccessStatusCode)
            {
                throw Translate((int)response.StatusCode, body);
            }

            var token = JsonSerializer.Deserialize<TokenResponse>(body, JsonOptions);
            if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
            {
                throw new DataServiceException(DataErrorKind.Server, "The server sent an empty sign-in answer.");
            }

            // SC1: kept through TokenStorageService only (SecureStorage), so the session can resume offline.
            await tokens.SaveAsync(new StoredSession
            {
                AccessToken = token.AccessToken,
                ExpiresAtUtc = token.ExpiresAtUtc,
                UserName = token.UserName,
                Roles = token.Roles ?? []
            });
            return new SignedInUser { UserName = token.UserName, Roles = token.Roles ?? [], ExpiresAtUtc = token.ExpiresAtUtc };
        }
    }

    public void SignOut() => _ = tokens.ClearAsync();

    public void InvalidateSessionForTesting() => tokens.BreakTokenForTesting();

    public Task<DashboardStats> GetDashboardStatsAsync(CancellationToken cancellationToken = default) =>
        CallAsync(async token =>
        {
            // The API has no "created today" filter and no summary endpoint: the counts come from the list endpoint
            // (TotalCount with pageSize 1), all requested together.
            var today = CountCreatedTodayAsync(token);
            var inTransit = CountAsync(CourierShipmentStatus.InTransit, token);
            var delivered = CountAsync(CourierShipmentStatus.Delivered, token);
            var failed = CountAsync(CourierShipmentStatus.Failed, token);
            await Task.WhenAll(today, inTransit, delivered, failed);
            return new DashboardStats
            {
                CreatedToday = await today,
                InTransit = await inTransit,
                Delivered = await delivered,
                Failed = await failed
            };
        }, cancellationToken);

    public Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default) =>
        CallAsync(async token =>
        {
            var page = await client.ListShipmentsAsync(
                query.Page,
                query.PageSize,
                query.Status is { } status ? ToApi(status) : null,
                string.IsNullOrWhiteSpace(query.City) ? null : query.City.Trim(),
                token);
            return new ShipmentPage
            {
                Items = page.Items.Select(ToModel).ToList(),
                Page = page.Page,
                PageSize = page.PageSize,
                TotalCount = page.TotalCount,
                TotalPages = page.TotalPages
            };
        }, cancellationToken);

    public Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default) =>
        CallAsync(async token => ToModel(await client.GetShipmentAsync(trackingNumber, token)), cancellationToken);

    public Task<IReadOnlyList<ScanEntry>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default) =>
        CallAsync<IReadOnlyList<ScanEntry>>(async token =>
            (await client.GetScanHistoryAsync(trackingNumber, token)).Select(ToModel).ToList(), cancellationToken);

    public async Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        var created = await CallAsync(async token => ToModel(await client.CreateShipmentAsync(new CreateShipmentRequest
        {
            TrackingNumber = draft.TrackingNumber,
            WeightKg = draft.WeightKg,
            RecipientName = draft.RecipientName,
            RecipientPhone = draft.RecipientPhone,
            RecipientAddress = draft.RecipientAddress,
            City = draft.City
        }, token)), cancellationToken);
        RaiseShipmentsChanged();
        return created;
    }

    public async Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        var updated = await CallAsync(async token => ToModel(await client.ReplaceShipmentAsync(trackingNumber, new UpdateShipmentRequest
        {
            WeightKg = draft.WeightKg,
            RecipientName = draft.RecipientName,
            RecipientPhone = draft.RecipientPhone,
            RecipientAddress = draft.RecipientAddress,
            City = draft.City
        }, cancellationToken: token)), cancellationToken);
        RaiseShipmentsChanged();
        return updated;
    }

    public async Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default)
    {
        var updated = await CallAsync(async token => ToModel(await client.UpdateShipmentStatusAsync(
            trackingNumber, new UpdateStatusRequest { Status = ToApi(status) }, cancellationToken: token)), cancellationToken);
        RaiseShipmentsChanged();
        return updated;
    }

    public async Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await CallAsync(async token =>
        {
            await client.DeleteShipmentAsync(trackingNumber, token);
            return true;
        }, cancellationToken);
        RaiseShipmentsChanged();
    }

    public void Dispose() => http.Dispose();

    private async Task<int> CountAsync(CourierShipmentStatus status, CancellationToken cancellationToken) =>
        (await client.ListShipmentsAsync(1, 1, status, null, cancellationToken)).TotalCount;

    /// <summary>The list is newest first, so read pages until a shipment from before today appears.</summary>
    private async Task<int> CountCreatedTodayAsync(CancellationToken cancellationToken)
    {
        var today = DateTime.Today;
        var count = 0;
        for (var page = 1; ; page++)
        {
            var result = await client.ListShipmentsAsync(page, DashboardPageSize, null, null, cancellationToken);
            foreach (var shipment in result.Items)
            {
                if (shipment.CreatedAtUtc.LocalDateTime.Date < today)
                {
                    return count;
                }

                count++;
            }

            if (page >= result.TotalPages)
            {
                return count;
            }
        }
    }

    private async Task<T> CallAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            return await call(cancellationToken);
        }
        catch (ApexPostApiException exception)
        {
            throw Translate(exception.StatusCode, exception.Response, exception);
        }
        catch (Exception exception) when (IsNetworkFailure(exception, cancellationToken))
        {
            throw new DataServiceException(DataErrorKind.Network, DataServiceException.Messages.Network, null, exception);
        }
    }

    private void RaiseShipmentsChanged() =>
        MainThread.BeginInvokeOnMainThread(() => ShipmentsChanged?.Invoke(this, EventArgs.Empty));

    private static bool IsNetworkFailure(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException ||
        (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested);

    /// <summary>Status code + ProblemDetails body → the message the screen shows (MAUI-DESIGN.md, error table).</summary>
    private static DataServiceException Translate(int statusCode, string? body, Exception? inner = null)
    {
        var problem = ProblemBody.Parse(body);
        return statusCode switch
        {
            400 => new DataServiceException(DataErrorKind.Validation, DataServiceException.Messages.Validation, problem.FieldErrors, inner),
            401 => new DataServiceException(DataErrorKind.SessionExpired, DataServiceException.Messages.SessionExpired, null, inner),
            403 => new DataServiceException(DataErrorKind.Forbidden, DataServiceException.Messages.Forbidden, null, inner),
            404 => new DataServiceException(DataErrorKind.NotFound, DataServiceException.Messages.NotFound, null, inner),
            409 => new DataServiceException(DataErrorKind.Conflict, problem.Detail ?? problem.Title ?? DataServiceException.Messages.Conflict, null, inner),
            429 => new DataServiceException(DataErrorKind.TooManyRequests, DataServiceException.Messages.TooManyRequests, null, inner),
            _ => new DataServiceException(DataErrorKind.Server, $"The server could not complete the request (HTTP {statusCode}). Try again.", null, inner)
        };
    }

    private static CourierShipmentStatus ToApi(ShipmentStatus status) => Enum.Parse<CourierShipmentStatus>(status.ToString());

    private static ShipmentStatus ToModel(CourierShipmentStatus status) => Enum.Parse<ShipmentStatus>(status.ToString());

    private static Shipment ToModel(ShipmentResponseV2 shipment) => new()
    {
        TrackingNumber = shipment.TrackingNumber,
        Status = ToModel(shipment.Status),
        WeightKg = shipment.WeightKg,
        RecipientName = shipment.Recipient?.Name ?? string.Empty,
        RecipientPhone = shipment.Recipient?.Phone ?? string.Empty,
        RecipientAddress = shipment.Recipient?.Address ?? string.Empty,
        City = shipment.Recipient?.City ?? string.Empty,
        LatestScan = shipment.LatestScan is { } scan ? $"{scan.ScanType} at {scan.Location}" : null,
        CreatedAtUtc = shipment.CreatedAtUtc,
        UpdatedAtUtc = shipment.UpdatedAtUtc,
        Version = shipment.Version
    };

    private static ScanEntry ToModel(ScanResponse scan) => new()
    {
        ScanType = scan.ScanType?.ToString() ?? "Scan",
        Location = scan.Location,
        CourierId = scan.CourierId,
        ScannedAtUtc = scan.ScannedAtUtc,
        Notes = scan.Notes,
        SignatureName = scan.SignatureName
    };

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed record TokenResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAtUtc, string UserName, string[]? Roles);
}
