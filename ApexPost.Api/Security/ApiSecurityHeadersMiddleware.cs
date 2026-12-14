namespace ApexPost.Api.Security;

/// <summary>
/// Week 6 A3 (SECURITY-FINDINGS.md, B-08): headers for every API response, found missing in the Burp header test.
/// nosniff stops a browser from treating a JSON or problem+json body as HTML or script; DENY stops the API (and the
/// Development Swagger UI) from being framed; no-referrer keeps tracking numbers in URLs out of Referer headers.
/// A full CSP is not set here because the Development Swagger UI needs its own scripts.
/// </summary>
public sealed class ApiSecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        return next(context);
    }
}
