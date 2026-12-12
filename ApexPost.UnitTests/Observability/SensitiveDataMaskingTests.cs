using ApexPost.Observability;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace ApexPost.UnitTests.Observability;

/// <summary>
/// Week 6 A5 proof: passwords, tokens, API keys and personal data never reach a log sink, whether they are logged as
/// scalar properties, inside destructured objects, or hidden in free text such as an Authorization header.
/// </summary>
public sealed class SensitiveDataMaskingTests
{
    private const string Jwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJjb3VyaWVyLTAwNyJ9.c2lnbmF0dXJlLXZhbHVl";

    [Fact]
    public void Sensitive_scalar_properties_are_masked_in_the_event_and_the_rendered_message()
    {
        var (logger, sink) = CreateLogger();

        logger.Information("Sign-in for {UserId} with {Password}, {AccessToken} and {ApiKey}",
            "admin", "P@ssw0rd-demo", Jwt, "partner-key-demo-123");

        var logEvent = Assert.Single(sink.Events);
        Assert.Equal(SensitiveDataMaskingEnricher.Mask, Scalar(logEvent, "Password"));
        Assert.Equal(SensitiveDataMaskingEnricher.Mask, Scalar(logEvent, "AccessToken"));
        Assert.Equal(SensitiveDataMaskingEnricher.Mask, Scalar(logEvent, "ApiKey"));
        Assert.Equal("admin", Scalar(logEvent, "UserId"));

        var rendered = logEvent.RenderMessage();
        Assert.DoesNotContain("P@ssw0rd-demo", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain(Jwt, rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("partner-key-demo-123", rendered, StringComparison.Ordinal);
    }

    [Fact]
    public void Sensitive_members_of_a_destructured_object_are_masked()
    {
        var (logger, sink) = CreateLogger();

        logger.Information("Login request {@Login}", new { UserName = "admin", Password = "P@ssw0rd-demo", RecipientPhone = "+44 7700 900123" });

        var login = Assert.IsType<StructureValue>(Assert.Single(sink.Events).Properties["Login"]);
        var members = login.Properties.ToDictionary(property => property.Name, property => ((ScalarValue)property.Value).Value);
        Assert.Equal("admin", members["UserName"]);
        Assert.Equal(SensitiveDataMaskingEnricher.Mask, members["Password"]);
        Assert.Equal(SensitiveDataMaskingEnricher.Mask, members["RecipientPhone"]);
    }

    [Fact]
    public void A_bearer_token_inside_free_text_is_masked_whatever_the_property_is_called()
    {
        var (logger, sink) = CreateLogger();

        logger.Warning("Upstream call failed with header {Header}", "Bearer " + Jwt);

        var header = Scalar(Assert.Single(sink.Events), "Header");
        Assert.Equal("Bearer " + SensitiveDataMaskingEnricher.Mask, header);
    }

    [Theory]
    [InlineData("Password", true)]
    [InlineData("X-API-Key", true)]
    [InlineData("api_key", true)]
    [InlineData("Authorization", true)]
    [InlineData("SignatureName", true)]
    [InlineData("RecipientName", true)]
    [InlineData("TrackingNumber", false)]
    [InlineData("CourierId", false)]
    [InlineData("StatusCode", false)]
    public void Property_names_are_classified(string name, bool sensitive) =>
        Assert.Equal(sensitive, SensitiveDataMaskingEnricher.IsSensitiveName(name));

    private static (Logger Logger, CollectingSink Sink) CreateLogger()
    {
        var sink = new CollectingSink();
        var logger = new LoggerConfiguration()
            .Enrich.With(new SensitiveDataMaskingEnricher())
            .WriteTo.Sink(sink)
            .CreateLogger();
        return (logger, sink);
    }

    private static object? Scalar(LogEvent logEvent, string name) =>
        Assert.IsType<ScalarValue>(logEvent.Properties[name]).Value;

    private sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
