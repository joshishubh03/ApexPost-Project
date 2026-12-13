namespace ApexPost.Client.Consumer;

/// <summary>Shape of the Development-only <c>/dev/token</c> response.</summary>
internal sealed record DevToken(string AccessToken, DateTimeOffset ExpiresAtUtc);
