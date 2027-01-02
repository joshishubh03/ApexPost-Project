using System.Text.Json;
using ApexPost.Branch.Models;
using ApexPost.Branch.Security;

namespace ApexPost.Branch.Offline;

/// <summary>
/// Week 10 (OF4): sends the outbox to the API. It starts when the connection comes back, when the app resumes, after
/// a new entry and from "Send now". Entries go oldest first, one at a time; a semaphore makes sure two sends never
/// run at once. Network errors, 429 and 5xx wait 2, 4, 8 ... seconds (at most 5 minutes) before the next try;
/// 400/403/404/422 mark the entry Failed; 409 marks it Conflict; 401 pauses sending until the next sign-in.
/// </summary>
public sealed class OutboxSender
{
    public static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly OutboxService outbox;
    private readonly IShipmentCacheRepository cache;
    private readonly IOutboxTransport transport;
    private readonly DeviceIdentity device;
    private readonly NotificationCenter notifications;
    private readonly Func<bool> isOnline;
    private CancellationTokenSource? retryTimer;
    private int triggeredWhileSending;

    public OutboxSender(OutboxService outbox, IShipmentCacheRepository cache, IOutboxTransport transport,
        DeviceIdentity device, NotificationCenter notifications, Func<bool> isOnline)
    {
        this.outbox = outbox;
        this.cache = cache;
        this.transport = transport;
        this.device = device;
        this.notifications = notifications;
        this.isOnline = isOnline;
        outbox.EntryAdded += (_, _) => Trigger("new entry");
    }

    /// <summary>True after a 401 until <see cref="Resume"/> (called after sign-in).</summary>
    public bool IsPaused { get; private set; }

    public bool IsSending { get; private set; }

    /// <summary>Raised on the UI thread when IsSending or IsPaused changes.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised when a 401 paused sending: App ends the session so the user signs in again.</summary>
    public event EventHandler? SessionExpired;

    /// <summary>
    /// Starts a send in the background (never throws). <paramref name="ignoreWait"/> is for events that make an old
    /// wait pointless (connection back, app resumed, signed in): the next try happens now, not up to 5 minutes later.
    /// </summary>
    public void Trigger(string reason, bool ignoreWait = false) => _ = SendPendingAsync(reason, ignoreWait);

    public void Resume()
    {
        IsPaused = false;
        RaiseStateChanged();
        Trigger("signed in", ignoreWait: true);
    }

    /// <summary>Sends every waiting entry whose next-try time has come. Returns how many were sent.</summary>
    public async Task<int> SendPendingAsync(string reason, bool ignoreWait = false)
    {
        if (IsPaused || !isOnline())
        {
            return 0;
        }

        // Never two sends at once: a trigger that arrives while one runs is remembered, so an entry added just as the
        // running send finishes is not left behind.
        if (!await gate.WaitAsync(0))
        {
            Interlocked.Exchange(ref triggeredWhileSending, 1);
            return 0;
        }

        var sent = 0;
        try
        {
            IsSending = true;
            RaiseStateChanged();
            var deviceId = await device.GetAsync();

            while (!IsPaused && isOnline())
            {
                // The oldest entry decides: if it is still waiting for its next try, newer ones wait behind it.
                // Otherwise a status change could reach the API before the shipment it belongs to.
                var next = OldestWaiting();
                if (next is null || (!ignoreWait && next.NextAttemptAt > DateTimeOffset.Now))
                {
                    break;
                }

                if (await SendOneAsync(next, deviceId))
                {
                    sent++;
                }
                else if (next.State == OutboxState.Waiting)
                {
                    // Keep the order: a later entry (for example a status change of the same shipment) must not
                    // overtake one that is waiting to be retried.
                    break;
                }
            }
        }
        catch (Exception)
        {
            // The sender must never crash the app; the entries stay in the outbox.
        }
        finally
        {
            IsSending = false;
            gate.Release();
            RaiseStateChanged();
            ScheduleNextRetry();
            if (Interlocked.Exchange(ref triggeredWhileSending, 0) == 1)
            {
                Trigger(reason);
            }
        }

        if (sent > 0)
        {
            notifications.Add(sent == 1 ? "1 change sent" : $"{sent} changes sent",
                $"Your offline changes reached the server ({reason}).", NotificationSource.App);
        }

        return sent;
    }

    private async Task<bool> SendOneAsync(OutboxEntry entry, string deviceId)
    {
        entry.Attempts++;
        SendResult result;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            result = await transport.SendAsync(entry, deviceId, timeout.Token);
        }
        catch (Exception)
        {
            result = new SendResult(SendOutcome.RetryLater, "No connection to the server.");
        }

        switch (result.Outcome)
        {
            case SendOutcome.Sent:
                outbox.Remove(entry.Id);
                var others = OtherEntriesFor(entry);
                if (result.Shipment is { } answered)
                {
                    var server = Shipment.CopyOf(answered, refreshedAt: DateTimeOffset.Now);
                    // Later changes of the same shipment were made on top of this one: they now expect the new version.
                    foreach (var later in others.Where(other => other.Operation == OutboxOperation.ChangeStatus))
                    {
                        later.ExpectedVersion = server.Version;
                        outbox.Update(later);
                    }

                    var local = cache.Get(entry.TrackingNumber);
                    cache.Save(others.Count > 0 && local is not null
                        ? Shipment.CopyOf(server, pending: true, status: local.Status)
                        : server);
                }
                else if (others.Count == 0 && cache.Get(entry.TrackingNumber) is { IsPendingSync: true } pendingLocal)
                {
                    cache.Save(Shipment.CopyOf(pendingLocal, pending: false));
                }

                return true;

            case SendOutcome.Rejected:
                entry.State = OutboxState.Failed;
                entry.LastError = result.Reason;
                outbox.Update(entry);
                notifications.Add("A change was not accepted", $"{entry.Summary} ({entry.TrackingNumber}): {result.Reason}",
                    NotificationSource.App, entry.TrackingNumber);
                return false;

            case SendOutcome.Conflict:
                entry.State = OutboxState.Conflict;
                entry.LastError = result.Reason;
                entry.ServerShipmentJson = result.Shipment is null ? null : JsonSerializer.Serialize(result.Shipment);
                outbox.Update(entry);
                notifications.Add("Conflict", $"{entry.TrackingNumber} was changed on the server. Open Sync to choose which version to keep.",
                    NotificationSource.App, entry.TrackingNumber);
                return false;

            case SendOutcome.Unauthorized:
                entry.Attempts--; // not the entry's fault
                outbox.Update(entry);
                IsPaused = true;
                MainThread.BeginInvokeOnMainThread(() => SessionExpired?.Invoke(this, EventArgs.Empty));
                return false;

            default:
                entry.LastError = result.Reason;
                entry.NextAttemptAt = DateTimeOffset.Now + (result.RetryAfter ?? WaitFor(entry.Attempts));
                outbox.Update(entry);
                return false;
        }
    }

    /// <summary>2, 4, 8, 16 ... seconds after each failed attempt, never more than 5 minutes.</summary>
    public static TimeSpan WaitFor(int attempts)
    {
        var seconds = Math.Pow(2, Math.Clamp(attempts, 1, 20));
        return TimeSpan.FromSeconds(Math.Min(seconds, MaxWait.TotalSeconds));
    }

    private List<OutboxEntry> OtherEntriesFor(OutboxEntry sent) =>
        outbox.GetAll().Where(entry => entry.Id != sent.Id && entry.TrackingNumber == sent.TrackingNumber &&
                                       entry.Operation != OutboxOperation.CreateIntake).ToList();

    private OutboxEntry? OldestWaiting() =>
        outbox.GetAll().Where(entry => entry.State == OutboxState.Waiting).OrderBy(entry => entry.CreatedAt).FirstOrDefault();

    /// <summary>One timer for the oldest waiting entry, so a retry happens without polling the outbox.</summary>
    private void ScheduleNextRetry()
    {
        retryTimer?.Cancel();
        if (IsPaused || OldestWaiting()?.NextAttemptAt is not { } nextAttempt)
        {
            return;
        }

        var delay = nextAttempt - DateTimeOffset.Now;
        if (delay < TimeSpan.Zero)
        {
            delay = TimeSpan.Zero;
        }

        var timer = retryTimer = new CancellationTokenSource();
        _ = Task.Delay(delay + TimeSpan.FromMilliseconds(200), timer.Token)
            .ContinueWith(task =>
            {
                if (!task.IsCanceled)
                {
                    Trigger("retry");
                }
            }, TaskScheduler.Default);
    }

    private void RaiseStateChanged() => MainThread.BeginInvokeOnMainThread(() => StateChanged?.Invoke(this, EventArgs.Empty));
}
