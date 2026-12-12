using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace ApexPost.Observability;

/// <summary>
/// Adds the signed-in user's ID (and the courier ID for couriers) to every log event of the request. Runs after
/// UseAuthentication. Only opaque IDs are logged - never names, e-mail addresses or tokens (no personal data).
/// </summary>
public sealed class UserLogContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        using (LogContext.PushProperty("UserId", GetUserId(context.User)))
        using (LogContext.PushProperty("CourierId", GetCourierId(context.User)))
        {
            await next(context);
        }
    }

    /// <summary>"sub" (API JWT) or NameIdentifier (Web cookie: the staff GUID); "anonymous" when not signed in.</summary>
    public static string GetUserId(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true
            ? user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "unknown"
            : "anonymous";

    public static string? GetCourierId(ClaimsPrincipal? user) => user?.FindFirst("courierId")?.Value;
}
