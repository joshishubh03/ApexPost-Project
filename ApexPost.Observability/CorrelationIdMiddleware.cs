using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace ApexPost.Observability;

/// <summary>
/// Gives every request a correlation ID, returns it in the X-Correlation-ID response header and adds it to every log
/// event written while the request runs. A caller-supplied GUID is kept (so a client can follow its own request);
/// otherwise the W3C trace ID is used, which makes a log line and its trace in the dashboard share the same ID.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";

    /// <summary>Same key as the Web app's own middleware, so request logging finds the ID in both hosts.</summary>
    public const string ItemKey = "ApexPost.CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Only a GUID is accepted from outside: a free-text header could inject fake log lines or huge values.
        var correlationId = Guid.TryParse(context.Request.Headers[HeaderName], out var supplied)
            ? supplied.ToString("D")
            : Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("D");

        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    public static string? GetCorrelationId(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Items.TryGetValue(ItemKey, out var value) ? value as string : null;
    }
}
