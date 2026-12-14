namespace ApexPost.Admin.Services;

/// <summary>
/// Security headers for every admin response (checked with Burp in A3). The CSP allows only this site: no inline
/// scripts or styles (the reconnect panel is our own markup in App.razor, styled from app.css), and 'self' in
/// connect-src also covers the Blazor Server WebSocket to the same host (CSP Level 3).
/// </summary>
public sealed class AdminSecurityHeadersMiddleware(RequestDelegate next)
{
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; " +
        "connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'; object-src 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = ContentSecurityPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        return next(context);
    }
}
