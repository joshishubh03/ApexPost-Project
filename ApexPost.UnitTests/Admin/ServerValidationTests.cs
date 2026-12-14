using ApexPost.Admin.Components.Shared;
using ApexPost.Client;

namespace ApexPost.UnitTests.Admin;

/// <summary>Week 6 B3: API field names are matched to the form model so errors appear under the right input.</summary>
public sealed class ServerValidationTests
{
    [Theory]
    [InlineData("weightKg", "WeightKg")]
    [InlineData("WeightKg", "WeightKg")]
    [InlineData("$.recipientPhone", "RecipientPhone")]
    [InlineData("city", "City")]
    [InlineData("unknownField", null)]
    [InlineData("", null)]
    public void Api_error_keys_map_to_model_properties(string key, string? expected) =>
        Assert.Equal(expected, ServerValidation.FindProperty(new CreateShipmentRequest(), key));
}
