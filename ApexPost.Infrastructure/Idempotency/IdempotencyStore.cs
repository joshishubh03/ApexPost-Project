using ApexPost.Infrastructure.Persistence;
using ApexPost.Infrastructure.Persistence.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Infrastructure.Idempotency;

/// <summary>What the client sent with its Idempotency-Key.</summary>
public sealed record IdempotencyRequest(string Key, string Method, string Path, string? UserName, string? DeviceId);

/// <summary>A response that was stored for a key and is returned again for a repeat.</summary>
public sealed record StoredResponse(string Method, string Path, int StatusCode, string? ContentType, string? Body, string? Location);

public enum IdempotencyOutcome
{
    /// <summary>First time this key is seen (or an abandoned attempt was taken over): run the request.</summary>
    Started,

    /// <summary>The key was already processed: return <see cref="IdempotencyBegin.Stored"/> without running again.</summary>
    Replay,

    /// <summary>Another request with the same key is still running.</summary>
    InProgress
}

public sealed record IdempotencyBegin(IdempotencyOutcome Outcome, StoredResponse? Stored = null);

/// <summary>Week 10 (OF5): remembers processed Idempotency-Keys in the IdempotencyKeys table.</summary>
public interface IIdempotencyStore
{
    Task<IdempotencyBegin> TryBeginAsync(IdempotencyRequest request, CancellationToken cancellationToken = default);

    Task CompleteAsync(string key, int statusCode, string? contentType, string? body, string? location, CancellationToken cancellationToken = default);

    /// <summary>Forgets a key whose request failed in a way that should be retried (5xx, 401, 403, 429, exception).</summary>
    Task AbandonAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>
/// SQL Server implementation. Each call uses its own short-lived DbContext, so it never mixes with the request's
/// unit of work. The primary key on [Key] makes "first request wins" safe when two copies arrive together.
/// </summary>
public sealed class SqlIdempotencyStore(DbContextOptions<ApexPostDbContext> options, TimeProvider clock) : IIdempotencyStore
{
    /// <summary>A started request that never finished (the server stopped) can be taken over after this time.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(60);

    public async Task<IdempotencyBegin> TryBeginAsync(IdempotencyRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.GetUtcNow().UtcDateTime;

        await using (var db = new ApexPostDbContext(options))
        {
            db.IdempotencyKeys.Add(new IdempotencyKeyRow
            {
                Key = request.Key,
                Method = request.Method,
                Path = Truncate(request.Path, 256)!,
                UserName = Truncate(request.UserName, 100),
                DeviceId = Truncate(request.DeviceId, 64),
                StatusCode = 0,
                CreatedAtUtc = now
            });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return new IdempotencyBegin(IdempotencyOutcome.Started);
            }
            catch (DbUpdateException exception) when (IsDuplicateKey(exception))
            {
                // Seen before: fall through and look at the stored row.
            }
        }

        await using var read = new ApexPostDbContext(options);
        var row = await read.IdempotencyKeys.SingleOrDefaultAsync(x => x.Key == request.Key, cancellationToken);
        if (row is null)
        {
            return new IdempotencyBegin(IdempotencyOutcome.InProgress);
        }

        if (row.StatusCode == 0)
        {
            if (row.CreatedAtUtc < now - StaleAfter)
            {
                // Only one caller can change the row it saw; for the others the created time no longer matches.
                var startedAt = row.CreatedAtUtc;
                var taken = await read.IdempotencyKeys
                    .Where(x => x.Key == request.Key && x.StatusCode == 0 && x.CreatedAtUtc == startedAt)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.CreatedAtUtc, now), cancellationToken);
                if (taken == 1)
                {
                    return new IdempotencyBegin(IdempotencyOutcome.Started);
                }
            }

            return new IdempotencyBegin(IdempotencyOutcome.InProgress);
        }

        return new IdempotencyBegin(
            IdempotencyOutcome.Replay,
            new StoredResponse(row.Method, row.Path, row.StatusCode, row.ContentType, row.ResponseBody, row.Location));
    }

    public async Task CompleteAsync(string key, int statusCode, string? contentType, string? body, string? location, CancellationToken cancellationToken = default)
    {
        await using var db = new ApexPostDbContext(options);
        var row = await db.IdempotencyKeys.SingleOrDefaultAsync(x => x.Key == key, cancellationToken);
        if (row is null)
        {
            return;
        }

        row.StatusCode = statusCode;
        row.ContentType = Truncate(contentType, 100);
        row.ResponseBody = body;
        row.Location = Truncate(location, 256);
        row.CompletedAtUtc = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AbandonAsync(string key, CancellationToken cancellationToken = default)
    {
        await using var db = new ApexPostDbContext(options);
        await db.IdempotencyKeys.Where(x => x.Key == key && x.StatusCode == 0).ExecuteDeleteAsync(cancellationToken);
    }

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2627 or 2601 };

    private static string? Truncate(string? value, int length) =>
        value is null ? null : value.Length <= length ? value : value[..length];
}
