using System.Security.Claims;
using ApexPost.Observability;
using Microsoft.AspNetCore.Http;

namespace ApexPost.UnitTests.Observability;

/// <summary>Week 6 A5: correlation and user IDs added to every log event of a request.</summary>
public sealed class CorrelationIdMiddlewareTests
{
    [Fact]
    public async Task A_caller_supplied_guid_is_kept_as_the_correlation_id()
    {
        var supplied = Guid.NewGuid().ToString("D");
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = supplied;
        string? seenByNext = null;

        await new CorrelationIdMiddleware(inner => { seenByNext = CorrelationIdMiddleware.GetCorrelationId(inner); return Task.CompletedTask; })
            .InvokeAsync(context);

        Assert.Equal(supplied, seenByNext);
    }

    [Fact]
    public async Task A_free_text_header_is_not_trusted()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "abc\r\nFAKE LOG LINE";

        await new CorrelationIdMiddleware(_ => Task.CompletedTask).InvokeAsync(context);

        var correlationId = CorrelationIdMiddleware.GetCorrelationId(context);
        Assert.False(string.IsNullOrWhiteSpace(correlationId));
        Assert.DoesNotContain("FAKE", correlationId, StringComparison.Ordinal);
    }

    [Fact]
    public void User_id_comes_from_the_sub_claim_and_never_from_names_or_email()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", "courier-007"),
            new Claim(ClaimTypes.Name, "Jordan Example"),
            new Claim(ClaimTypes.Email, "jordan@example.test"),
            new Claim("courierId", "courier-007")
        ], authenticationType: "Test"));

        Assert.Equal("courier-007", UserLogContextMiddleware.GetUserId(user));
        Assert.Equal("courier-007", UserLogContextMiddleware.GetCourierId(user));
        Assert.Equal("anonymous", UserLogContextMiddleware.GetUserId(new ClaimsPrincipal(new ClaimsIdentity())));
    }
}
