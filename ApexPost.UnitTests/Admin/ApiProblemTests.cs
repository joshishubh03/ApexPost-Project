using ApexPost.Admin.Services;
using ApexPost.Client;

namespace ApexPost.UnitTests.Admin;

/// <summary>Week 6 B3: API errors become clear messages in the admin panel.</summary>
public sealed class ApiProblemTests
{
    [Fact]
    public void A_validation_problem_keeps_every_field_error()
    {
        const string body = """
            {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.",
             "status":400,"errors":{"weightKg":["Weight must be between 0.1 and 70 kg."],"trackingNumber":["Bad format.","Required."]},
             "traceId":"00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"}
            """;

        var problem = ApiProblem.FromResponse(400, body);

        Assert.Equal(400, problem.StatusCode);
        Assert.Equal("One or more validation errors occurred.", problem.Title);
        Assert.Equal("Weight must be between 0.1 and 70 kg.", Assert.Single(problem.FieldErrors["WeightKg"]));
        Assert.Equal(2, problem.FieldErrors["trackingNumber"].Length);
        Assert.NotNull(problem.TraceId);
        Assert.Contains("4bf92f3577b34da6a3ce929d0e0e4736", problem.TraceId, StringComparison.Ordinal);
        Assert.Contains("Correct the highlighted fields", problem.UserMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(401, "Your session has expired")]
    [InlineData(403, "not allowed")]
    [InlineData(404, "not found")]
    [InlineData(409, "conflicts")]
    [InlineData(500, "unexpected problem")]
    public void Each_status_code_has_its_own_message(int status, string expected)
    {
        var problem = ApiProblem.FromResponse(status, """{"title":"x","detail":"Shipment APX-10000001 can no longer be edited."}""");

        Assert.Contains(expected, problem.UserMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Shipment APX-10000001 can no longer be edited.", problem.Detail);
    }

    [Fact]
    public void A_body_that_is_not_json_still_gives_a_usable_problem()
    {
        var problem = ApiProblem.FromResponse(502, "<html>Bad gateway</html>");

        Assert.Equal(502, problem.StatusCode);
        Assert.Equal("Request failed", problem.Title);
        Assert.Empty(problem.FieldErrors);
    }

    [Fact]
    public void A_typed_client_exception_is_read_from_its_response_body()
    {
        var exception = new ApexPostApiException(
            "Conflict", 409, """{"title":"Conflict","detail":"Only Created shipments can be deleted."}""",
            new Dictionary<string, IEnumerable<string>>(), null);

        var problem = ApiProblem.FromException(exception);

        Assert.Equal(409, problem.StatusCode);
        Assert.Equal("Only Created shipments can be deleted.", problem.Detail);
    }

    [Theory]
    [InlineData("/shipments", true)]
    [InlineData("/shipments/APX-10000001?saved=updated", true)]
    [InlineData("/", true)]
    [InlineData("//evil.example/steal", false)]
    [InlineData("/\\evil.example", false)]
    [InlineData("https://evil.example", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_local_return_urls_are_followed(string? url, bool local)
    {
        Assert.Equal(local, LocalUrl.IsLocal(url));
        Assert.Equal(local ? url : "/", LocalUrl.OrHome(url));
    }

    [Fact]
    public void The_session_principal_carries_the_roles_and_the_token_but_no_password()
    {
        var token = new TokenResponse("header.payload.signature", "Bearer", DateTimeOffset.UtcNow.AddMinutes(30), "admin", ["Admin"]);

        var principal = AdminClaims.CreatePrincipal(token);

        Assert.True(principal.IsInRole(AdminClaims.AdminRole));
        Assert.Equal("admin", principal.Identity?.Name);
        Assert.Equal("header.payload.signature", principal.FindFirst(AdminClaims.AccessToken)?.Value);
    }
}
