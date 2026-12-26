using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// The open dispatch bag (UC3). The scanner (scanner?purpose=bag) and the bag page share it, so the scanner can show
/// a live count and the bag page shows the same list when the user comes back. Rules (decision D7): a tracking
/// number must have the APX format, must exist in the API, must not already be in the bag, and the bag stops at the
/// limit set in Settings.
/// </summary>
public sealed class BagService(IShipmentDataService data, AppSettings settings)
{
    private readonly List<BagItem> items = [];
    private int bagSequence;

    /// <summary>Raised on the UI thread after the bag changed.</summary>
    public event EventHandler? Changed;

    public string BagNumber { get; private set; } = string.Empty;

    public DateTime? StartedAtLocal { get; private set; }

    public IReadOnlyList<BagItem> Items => items;

    public int Count => items.Count;

    public int Limit => settings.BagLimit;

    public bool IsFull => Count >= Limit;

    public int DuplicatesRejected { get; private set; }

    public int UnknownRejected { get; private set; }

    public async Task<BagAddResult> TryAddAsync(string value, CancellationToken cancellationToken = default)
    {
        var trackingNumber = TrackingNumbers.Normalize(value);
        if (trackingNumber is null)
        {
            return new BagAddResult(BagAddOutcome.InvalidFormat, $"\"{value}\" is not an ApexPost tracking number.");
        }

        if (items.Any(item => item.TrackingNumber == trackingNumber))
        {
            DuplicatesRejected++;
            OnChanged();
            return new BagAddResult(BagAddOutcome.Duplicate, $"{trackingNumber} is already in this bag.");
        }

        if (IsFull)
        {
            return new BagAddResult(BagAddOutcome.Full, $"The bag is full ({Limit} parcels). Close it and start a new one.");
        }

        Shipment shipment;
        try
        {
            shipment = await data.GetShipmentAsync(trackingNumber, cancellationToken);
        }
        catch (DataServiceException exception) when (exception.Kind == DataErrorKind.NotFound)
        {
            UnknownRejected++;
            OnChanged();
            return new BagAddResult(BagAddOutcome.Unknown, $"{trackingNumber} is not a known shipment. Not added.");
        }
        catch (DataServiceException exception) when (exception.Kind == DataErrorKind.SessionExpired)
        {
            throw;
        }
        catch (DataServiceException exception)
        {
            return new BagAddResult(BagAddOutcome.Error, $"Could not check {trackingNumber}: {exception.Message} Not added.");
        }

        // A second scan of the same label may have finished while the API call was running.
        if (items.Any(item => item.TrackingNumber == trackingNumber))
        {
            DuplicatesRejected++;
            OnChanged();
            return new BagAddResult(BagAddOutcome.Duplicate, $"{trackingNumber} is already in this bag.");
        }

        StartedAtLocal ??= DateTime.Now;
        if (string.IsNullOrEmpty(BagNumber))
        {
            BagNumber = NewBagNumber();
        }

        var added = new BagItem
        {
            TrackingNumber = trackingNumber,
            City = string.IsNullOrWhiteSpace(shipment.City) ? "Unknown city" : shipment.City,
            WeightKg = shipment.WeightKg,
            ScannedAtLocal = DateTime.Now
        };
        items.Add(added);
        OnChanged();
        return new BagAddResult(BagAddOutcome.Added, string.Create(CultureInfo.CurrentCulture, $"{trackingNumber} added ({Count} of {Limit})."), added);
    }

    public void Remove(string trackingNumber)
    {
        if (items.RemoveAll(item => item.TrackingNumber == trackingNumber) > 0)
        {
            OnChanged();
        }
    }

    /// <summary>Closes the bag: returns everything about it and starts an empty one.</summary>
    public DispatchBag Close()
    {
        var bag = new DispatchBag
        {
            BagNumber = string.IsNullOrEmpty(BagNumber) ? NewBagNumber() : BagNumber,
            Items = [.. items],
            StartedAtLocal = StartedAtLocal ?? DateTime.Now,
            ClosedAtLocal = DateTime.Now,
            Limit = Limit,
            DuplicatesRejected = DuplicatesRejected,
            UnknownRejected = UnknownRejected
        };
        Reset();
        return bag;
    }

    public void Reset()
    {
        items.Clear();
        BagNumber = string.Empty;
        StartedAtLocal = null;
        DuplicatesRejected = 0;
        UnknownRejected = 0;
        OnChanged();
    }

    private string NewBagNumber() => $"BAG-{DateTime.Now:yyyyMMdd}-{++bagSequence:00}";

    private void OnChanged() => MainThread.BeginInvokeOnMainThread(() => Changed?.Invoke(this, EventArgs.Empty));
}
