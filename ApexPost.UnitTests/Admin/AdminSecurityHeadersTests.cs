using ApexPost.Admin.Services;
using Microsoft.AspNetCore.Http;

namespace ApexPost.UnitTests.Admin;

/// <summary>
/// Week 6 A2 regression tests for the admin panel's security headers (finding F-03, Sonar S7039): the Content
/// Security Policy allows no inline script or style and no WebSocket to other hosts.
/// </summary>
public sealed class AdminSecurityHeadersTests
{
    [Fact]
    public async Task Every_response_gets_a_strict_content_security_policy()
    {
        var context = new DefaultHttpContext();
        var middleware = new AdminSecurityHeadersMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        var csp = context.Response.Headers.ContentSecurityPolicy.ToString();
        Assert.Contains("default-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("script-src 'self';", csp, StringComparison.Ordinal);
        Assert.Contains("style-src 'self';", csp, StringComparison.Ordinal);
        Assert.Contains("connect-src 'self';", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-inline", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("ws:", csp, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_response_blocks_framing_and_mime_sniffing()
    {
        var context = new DefaultHttpContext();
        var middleware = new AdminSecurityHeadersMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        Assert.Equal("DENY", context.Response.Headers.XFrameOptions.ToString());
        Assert.Equal("nosniff", context.Response.Headers.XContentTypeOptions.ToString());
        Assert.Equal("no-referrer", context.Response.Headers["Referrer-Policy"].ToString());
    }
}
