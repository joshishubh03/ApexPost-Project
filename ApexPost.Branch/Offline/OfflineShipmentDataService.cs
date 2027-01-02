using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.Offline;

/// <summary>
/// Week 10 (OF2, OF3): the offline-first data service the ViewModels use. It wraps the Week 8 API service:
/// <list type="bullet">
/// <item>reads go to the API when online and are saved in the Couchbase cache; offline (or when the API cannot be
/// reached) they come from the cache, with "Last updated";</item>
/// <item>creating a shipment and changing a status are saved in Couchbase first and queued in the outbox; the
/// <see cref="OutboxSender"/> sends them (counter intakes go through <see cref="IntakeStore"/> the same way);</item>
/// <item>editing details and deleting stay online-only (the API's rules for them need the server).</item>
/// </list>
/// ViewModels only see <see cref="IShipmentDataService"/>; none of them touches Couchbase.
/// </summary>
public sealed class OfflineShipmentDataService : IShipmentDataService
{
    public const string LastUpdatedKey = "shipments.last-updated";

    private readonly IShipmentDataService inner;
    private readonly IShipmentCacheRepository cache;
    private readonly IMetaRepository meta;
    private readonly OutboxService outbox;
    private readonly Func<bool> isOnline;

    public OfflineShipmentDataService(IShipmentDataService inner, IShipmentCacheRepository cache, IMetaRepository meta,
        OutboxService outbox, Func<bool> isOnline)
    {
        this.inner = inner;
        this.cache = cache;
        this.meta = meta;
        this.outbox = outbox;
        this.isOnline = isOnline;
        inner.ShipmentsChanged += (_, _) => ShipmentsChanged?.Invoke(this, EventArgs.Empty);
    }

    public string SourceName => $"{inner.SourceName}, Couchbase Lite cache and outbox";

    public event EventHandler? ShipmentsChanged;

    public DateTimeOffset? LastUpdated =>
        DateTimeOffset.TryParse(meta.Get(LastUpdatedKey), out var value) ? value : null;

    public Task<SignedInUser> SignInAsync(string userName, string password, CancellationToken cancellationToken = default) =>
        inner.SignInAsync(userName, password, cancellationToken);

    public void SignOut() => inner.SignOut();

    public void InvalidateSessionForTesting() => inner.InvalidateSessionForTesting();

    public async Task<DashboardStats> GetDashboardStatsAsync(CancellationToken cancellationToken = default)
    {
        if (isOnline())
        {
            try
            {
                return await inner.GetDashboardStatsAsync(cancellationToken);
            }
            catch (DataServiceException exception) when (exception.Kind == DataErrorKind.Network)
            {
                // fall through to the cache
            }
        }

        var all = cache.GetAll();
        var today = DateTime.Today;
        return new DashboardStats
        {
            CreatedToday = all.Count(shipment => shipment.CreatedAtUtc.LocalDateTime.Date == today),
            InTransit = all.Count(shipment => shipment.Status == ShipmentStatus.InTransit),
            Delivered = all.Count(shipment => shipment.Status == ShipmentStatus.Delivered),
            Failed = all.Count(shipment => shipment.Status == ShipmentStatus.Failed),
            FromCache = true
        };
    }

    public async Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default)
    {
        if (isOnline())
        {
            try
            {
                var page = await inner.GetShipmentsAsync(query, cancellationToken);
                SaveToCache(page.Items);
                var now = DateTimeOffset.Now;
                meta.Set(LastUpdatedKey, now.ToString("O"));

                // Shipments created on this phone and not sent yet are not on the server: show them on page 1.
                var pending = query.Page == 1 ? PendingCreates(query, page.Items) : [];
                return new ShipmentPage
                {
                    Items = pending.Concat(page.Items.Select(MergePending)).ToList(),
                    Page = page.Page,
                    PageSize = page.PageSize,
                    TotalCount = page.TotalCount + pending.Count,
                    TotalPages = page.TotalPages,
                    LastUpdated = now
                };
            }
            catch (DataServiceException exception) when (exception.Kind == DataErrorKind.Network)
            {
                // fall through to the cache
            }
        }

        return GetCachedShipments(query);
    }

    /// <summary>OF2: one page from the Couchbase cache, filtered and paged like the API (newest first).</summary>
    public ShipmentPage GetCachedShipments(ShipmentQuery query)
    {
        var matches = cache.GetAll()
            .Where(shipment => query.Status is null || shipment.Status == query.Status)
            .Where(shipment => string.IsNullOrWhiteSpace(query.City) ||
                               string.Equals(shipment.City, query.City.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(shipment => shipment.CreatedAtUtc)
            .ToList();
        var pageSize = Math.Max(1, query.PageSize);
        var totalPages = (int)Math.Ceiling(matches.Count / (double)pageSize);
        var page = Math.Clamp(query.Page, 1, Math.Max(1, totalPages));
        return new ShipmentPage
        {
            Items = matches.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = matches.Count,
            TotalPages = totalPages,
            FromCache = true,
            LastUpdated = LastUpdated
        };
    }

    public async Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        var cached = cache.Get(trackingNumber);
        if (cached is { IsPendingSync: true })
        {
            // The change made on this phone is newer than the server's copy until the outbox has sent it.
            return cached;
        }

        if (isOnline())
        {
            try
            {
                var shipment = await inner.GetShipmentAsync(trackingNumber, cancellationToken);
                SaveToCache([shipment]);
                return Shipment.CopyOf(shipment, refreshedAt: DateTimeOffset.Now);
            }
            catch (DataServiceException exception) when (exception.Kind == DataErrorKind.Network && cached is not null)
            {
                return cached;
            }
        }

        return cached ?? throw new DataServiceException(DataErrorKind.Network,
            "This shipment is not saved on this phone yet. Open it once while online to keep it for offline use.");
    }

    public async Task<IReadOnlyList<ScanEntry>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        if (!isOnline() || cache.Get(trackingNumber) is { IsPendingSync: true })
        {
            return [];
        }

        try
        {
            return await inner.GetScansAsync(trackingNumber, cancellationToken);
        }
        catch (DataServiceException exception) when (exception.Kind is DataErrorKind.Network or DataErrorKind.NotFound)
        {
            return [];
        }
    }

    /// <summary>OF3: saved in Couchbase and queued; the outbox sends POST api/v2/shipments.</summary>
    public Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        if (cache.Get(draft.TrackingNumber) is not null)
        {
            throw new DataServiceException(DataErrorKind.Conflict, $"A shipment with tracking number {draft.TrackingNumber} already exists.");
        }

        var now = DateTimeOffset.UtcNow;
        var shipment = new Shipment
        {
            TrackingNumber = draft.TrackingNumber,
            Status = ShipmentStatus.Created,
            WeightKg = draft.WeightKg ?? 0m,
            RecipientName = draft.RecipientName,
            RecipientPhone = draft.RecipientPhone,
            RecipientAddress = draft.RecipientAddress,
            City = draft.City,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            IsPendingSync = true
        };
        cache.Save(shipment);
        outbox.Enqueue(OutboxOperation.CreateShipment, draft.TrackingNumber, new
        {
            trackingNumber = draft.TrackingNumber,
            weightKg = draft.WeightKg,
            recipientName = draft.RecipientName,
            recipientPhone = draft.RecipientPhone,
            recipientAddress = draft.RecipientAddress,
            city = draft.City
        }, "New shipment");
        RaiseChanged();
        return Task.FromResult(shipment);
    }

    /// <summary>
    /// UC5 CSV import: online the row goes straight to the API, so its 400 or 409 can be shown against the row. Offline
    /// it is queued like any other new shipment (the result then has IsPendingSync).
    /// </summary>
    public async Task<Shipment> ImportShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        if (!isOnline() || cache.Get(draft.TrackingNumber) is { IsPendingSync: true })
        {
            return await CreateShipmentAsync(draft, cancellationToken);
        }

        var created = await inner.CreateShipmentAsync(draft, cancellationToken);
        SaveToCache([created]);
        return created;
    }

    /// <summary>Editing details needs the server (validation and the Created-only rule): online only.</summary>
    public async Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        RequireOnline("Editing shipment details needs a connection. Status changes and counter intakes work offline.");
        if (PhoneMask.IsMasked(draft.RecipientPhone))
        {
            draft = await WithRealPhoneAsync(trackingNumber, draft, cancellationToken);
        }

        var updated = await inner.UpdateShipmentAsync(trackingNumber, draft, cancellationToken);
        SaveToCache([updated]);
        return updated;
    }

    /// <summary>OF3/OF6: saved in Couchbase and queued with the version the phone last saw (sent as If-Match).</summary>
    public async Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default)
    {
        var current = cache.Get(trackingNumber);
        if (current is null && isOnline())
        {
            current = await inner.GetShipmentAsync(trackingNumber, cancellationToken);
            SaveToCache([current]);
        }

        if (current is null)
        {
            throw new DataServiceException(DataErrorKind.NotFound, "This shipment is not saved on this phone, so its status cannot be changed offline.");
        }

        var updated = Shipment.CopyOf(current, pending: true, status: status, updatedAtUtc: DateTimeOffset.UtcNow);
        cache.Save(updated);
        outbox.Enqueue(OutboxOperation.ChangeStatus, trackingNumber, new { status = status.ToString() },
            $"Status → {ShipmentStatusInfo.ToDisplayText(status)}", current.Version);
        RaiseChanged();
        return updated;
    }

    public async Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        RequireOnline("Deleting a shipment needs a connection.");
        await inner.DeleteShipmentAsync(trackingNumber, cancellationToken);
        cache.Delete(trackingNumber);
    }

    /// <summary>D3: removes cached shipments not changed for <paramref name="age"/> (never ones still waiting to send).</summary>
    public void PruneCache(TimeSpan age)
    {
        try
        {
            var cutoff = DateTimeOffset.UtcNow - age;
            foreach (var shipment in cache.GetAll().Where(shipment => !shipment.IsPendingSync && shipment.UpdatedAtUtc < cutoff))
            {
                cache.Delete(shipment.TrackingNumber);
            }
        }
        catch (Exception)
        {
            // Clean-up must never stop the app from starting.
        }
    }

    /// <summary>OF7: a change listener on the shipments cache; dispose it when the page closes.</summary>
    public IDisposable ListenForChanges(Action changed) => cache.Listen(changed);

    public int CachedCount => cache.Count;

    /// <summary>OF6 "Keep the server's version" (and "Discard" for a Failed entry): drop the local change.</summary>
    public async Task KeepServerVersionAsync(OutboxEntry entry)
    {
        outbox.Remove(entry.Id);
        var server = entry.ServerShipmentJson is null ? null : System.Text.Json.JsonSerializer.Deserialize<Shipment>(entry.ServerShipmentJson);
        if (server is null && isOnline())
        {
            try
            {
                server = await inner.GetShipmentAsync(entry.TrackingNumber);
            }
            catch (DataServiceException)
            {
                server = null;
            }
        }

        var othersWaiting = outbox.GetAll().Any(other => other.TrackingNumber == entry.TrackingNumber && other.Operation != OutboxOperation.CreateIntake);
        if (server is not null)
        {
            cache.Save(othersWaiting ? Shipment.CopyOf(server, pending: true) : server);
        }
        else if (entry.Operation == OutboxOperation.CreateShipment && !othersWaiting)
        {
            cache.Delete(entry.TrackingNumber); // never reached the server
        }

        RaiseChanged();
    }

    /// <summary>OF6 "Send mine again": the entry goes back to Waiting with the server's version as If-Match.</summary>
    public void SendMineAgain(OutboxEntry entry)
    {
        var server = entry.ServerShipmentJson is null ? null : System.Text.Json.JsonSerializer.Deserialize<Shipment>(entry.ServerShipmentJson);
        outbox.Retry(entry, server?.Version);
    }

    /// <summary>
    /// The edit form was filled from the cache, where the phone is masked. An untouched mask means "phone not changed",
    /// so the server's number is sent; the mask itself must never reach the server.
    /// </summary>
    private async Task<ShipmentDraft> WithRealPhoneAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken)
    {
        var server = await inner.GetShipmentAsync(trackingNumber, cancellationToken);
        if (draft.RecipientPhone != PhoneMask.Mask(server.RecipientPhone))
        {
            const string message = "Enter the full phone number.";
            throw new DataServiceException(DataErrorKind.Validation, DataServiceException.Messages.Validation,
                new Dictionary<string, string[]> { ["recipientphone"] = [message] });
        }

        return new ShipmentDraft
        {
            TrackingNumber = draft.TrackingNumber,
            WeightKg = draft.WeightKg,
            RecipientName = draft.RecipientName,
            RecipientPhone = server.RecipientPhone,
            RecipientAddress = draft.RecipientAddress,
            City = draft.City
        };
    }

    private void RequireOnline(string message)
    {
        if (!isOnline())
        {
            throw new DataServiceException(DataErrorKind.Network, message);
        }
    }

    /// <summary>Saves API shipments, but never over a local change that is still waiting in the outbox.</summary>
    private void SaveToCache(IEnumerable<Shipment> shipments)
    {
        try
        {
            foreach (var shipment in shipments)
            {
                if (cache.Get(shipment.TrackingNumber) is not { IsPendingSync: true })
                {
                    cache.Save(Shipment.CopyOf(shipment, refreshedAt: DateTimeOffset.Now));
                }
            }
        }
        catch (Exception)
        {
            // A cache write must never break a screen that already has its data from the API.
        }
    }

    private Shipment MergePending(Shipment fromApi) =>
        cache.Get(fromApi.TrackingNumber) is { IsPendingSync: true } local ? local : fromApi;

    private List<Shipment> PendingCreates(ShipmentQuery query, IReadOnlyList<Shipment> onPage)
    {
        var shown = onPage.Select(shipment => shipment.TrackingNumber).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var queued = outbox.GetAll()
            .Where(entry => entry.Operation == OutboxOperation.CreateShipment)
            .Select(entry => entry.TrackingNumber)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return cache.GetAll()
            .Where(shipment => shipment.IsPendingSync && queued.Contains(shipment.TrackingNumber) && !shown.Contains(shipment.TrackingNumber))
            .Where(shipment => query.Status is null || shipment.Status == query.Status)
            .Where(shipment => string.IsNullOrWhiteSpace(query.City) ||
                               string.Equals(shipment.City, query.City.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(shipment => shipment.CreatedAtUtc)
            .ToList();
    }

    private void RaiseChanged() => MainThread.BeginInvokeOnMainThread(() => ShipmentsChanged?.Invoke(this, EventArgs.Empty));
}
