using System.Text;
using ApexPost.Infrastructure.Idempotency;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Api.Idempotency;

/// <summary>
/// Week 10 (OF5): makes POST, PUT and PATCH safe to repeat. The Branch app sends each outbox entry with
/// "Idempotency-Key: &lt;outbox id&gt;" (and "X-Device-Id"). The first request runs and its response is stored in
/// IdempotencyKeys; a repeat with the same key gets the stored response back (header Idempotent-Replayed: true) and
/// does not run again, so SQL Server gets each change exactly once even when the app resends after a lost reply.
/// Runs after authentication and authorization, so only authorised requests are remembered.
/// </summary>
public sealed class IdempotencyMiddleware(RequestDelegate next, ILogger<IdempotencyMiddleware> logger)
{
    public const string KeyHeader = "Idempotency-Key";
    public const string DeviceHeader = "X-Device-Id";
    public const string ReplayedHeader = "Idempotent-Replayed";
    private const int MaxKeyLength = 64;
    private const int MaxStoredBodyBytes = 64 * 1024;

    public async Task InvokeAsync(HttpContext context, IIdempotencyStore store)
    {
        var request = context.Request;
        if (!(HttpMethods.IsPost(request.Method) || HttpMethods.IsPatch(request.Method) || HttpMethods.IsPut(request.Method)) ||
            !request.Headers.TryGetValue(KeyHeader, out var values) ||
            string.IsNullOrWhiteSpace(values.ToString()))
        {
            await next(context);
            return;
        }

        var key = values.ToString().Trim();
        if (key.Length > MaxKeyLength || key.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_')))
        {
            await WriteProblemAsync(context, StatusCodes.Status400BadRequest, "Invalid Idempotency-Key.",
                $"The Idempotency-Key must be at most {MaxKeyLength} letters, digits, '-' or '_' (for example a GUID).");
            return;
        }

        var deviceId = request.Headers[DeviceHeader].ToString();
        var path = request.Path.Value ?? string.Empty;
        var begin = await store.TryBeginAsync(new IdempotencyRequest(
            key,
            request.Method.ToUpperInvariant(),
            path,
            context.User.Identity?.Name,
            string.IsNullOrWhiteSpace(deviceId) ? null : deviceId.Trim()), context.RequestAborted);

        switch (begin.Outcome)
        {
            case IdempotencyOutcome.InProgress:
                context.Response.Headers.RetryAfter = "2";
                await WriteProblemAsync(context, StatusCodes.Status409Conflict, "Request already in progress.",
                    "A request with this Idempotency-Key is still being processed. Try again in a moment.");
                return;

            case IdempotencyOutcome.Replay:
                await ReplayAsync(context, begin.Stored!);
                return;
        }

        // First time: run the request with the response buffered, then remember what was returned.
        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context);
        }
        catch
        {
            context.Response.Body = originalBody;
            await store.AbandonAsync(key, CancellationToken.None);
            throw;
        }

        context.Response.Body = originalBody;
        var status = context.Response.StatusCode;
        if (status >= 500 || status is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden or StatusCodes.Status429TooManyRequests)
        {
            // Nothing was changed, or the client must sign in again: let the same key run again later.
            await store.AbandonAsync(key, CancellationToken.None);
        }
        else
        {
            var body = buffer.Length <= MaxStoredBodyBytes ? Encoding.UTF8.GetString(buffer.ToArray()) : null;
            await store.CompleteAsync(key, status, context.Response.ContentType, body, context.Response.Headers.Location.ToString(), CancellationToken.None);
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Idempotency-Key stored for {Method} {Path}: {Status}", request.Method, path, status);
            }
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(originalBody, context.RequestAborted);
    }

    private async Task ReplayAsync(HttpContext context, StoredResponse stored)
    {
        if (!string.Equals(stored.Method, context.Request.Method, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(stored.Path, context.Request.Path.Value, StringComparison.OrdinalIgnoreCase))
        {
            await WriteProblemAsync(context, StatusCodes.Status422UnprocessableEntity, "Idempotency-Key reused.",
                "This Idempotency-Key was already used for a different request.");
            return;
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Idempotency-Key replayed for {Method} {Path}: {Status}", stored.Method, stored.Path, stored.StatusCode);
        }

        context.Response.StatusCode = stored.StatusCode;
        context.Response.Headers[ReplayedHeader] = "true";
        if (!string.IsNullOrEmpty(stored.Location))
        {
            context.Response.Headers.Location = stored.Location;
        }

        if (!string.IsNullOrEmpty(stored.ContentType))
        {
            context.Response.ContentType = stored.ContentType;
        }

        if (!string.IsNullOrEmpty(stored.Body))
        {
            await context.Response.WriteAsync(stored.Body, context.RequestAborted);
        }
    }

    private static Task WriteProblemAsync(HttpContext context, int status, string title, string detail)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(
            new ProblemDetails { Status = status, Title = title, Detail = detail, Instance = context.Request.Path },
            options: null,
            contentType: "application/problem+json",
            cancellationToken: context.RequestAborted);
    }
}
