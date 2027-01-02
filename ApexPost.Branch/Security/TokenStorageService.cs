using System.Text.Json;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Security;

/// <summary>A signed-in session as it is kept in SecureStorage.</summary>
public sealed class StoredSession
{
    public string AccessToken { get; init; } = string.Empty;

    /// <summary>The ApexPost API issues no refresh token today; the slot is kept so the storage shape does not change.</summary>
    public string? RefreshToken { get; init; }

    public DateTimeOffset ExpiresAtUtc { get; init; }

    public string UserName { get; init; } = string.Empty;

    public IReadOnlyList<string> Roles { get; init; } = [];

    public bool IsExpired => ExpiresAtUtc <= DateTimeOffset.UtcNow.AddSeconds(30);

    public SignedInUser ToUser() => new() { UserName = UserName, Roles = Roles, ExpiresAtUtc = ExpiresAtUtc };
}

/// <summary>
/// Week 10 (SC1, SC2): the only place tokens are kept, following the SecureDeviceHub TokenStorageService pattern.
/// SecureStorage uses the Android Keystore (EncryptedSharedPreferences) and DPAPI on Windows. The token is also held in
/// memory (<see cref="AccessToken"/>) so <see cref="AuthTokenHandler"/> does not read SecureStorage for every request.
/// Nothing here is ever logged or shown; Settings shows only the user name and the expiry time.
/// </summary>
public sealed class TokenStorageService
{
    private const string SessionKey = "apexpost.session.v1";
    private const string MigratedFlag = "apexpost.tokens.migrated.week10";

    // Names a Week 7-9 build could have used in Preferences. Our Weeks 7-9 kept the token in memory only, so normally
    // nothing is found; the check still runs once so an old install never keeps a token in plain Preferences.
    private static readonly string[] OldPreferenceKeys = ["access_token", "accessToken", "auth_token", "jwt", "refresh_token", "refreshToken"];

    private readonly ISecureStorage secureStorage;
    private readonly IPreferences preferences;

    public TokenStorageService()
        : this(SecureStorage.Default, Preferences.Default)
    {
    }

    public TokenStorageService(ISecureStorage secureStorage, IPreferences preferences)
    {
        this.secureStorage = secureStorage;
        this.preferences = preferences;
    }

    /// <summary>The current access token in memory, or null when signed out.</summary>
    public string? AccessToken { get; private set; }

    /// <summary>Set when SecureStorage failed (SC2): the sign-in page shows it once.</summary>
    public string? LastProblem { get; private set; }

    /// <summary>SC1: moves tokens found in Preferences into SecureStorage once, then deletes the old values.</summary>
    public async Task MigrateFromPreferencesAsync()
    {
        if (preferences.Get(MigratedFlag, false))
        {
            return;
        }

        try
        {
            var access = OldPreferenceKeys.Take(4).Select(key => preferences.Get<string?>(key, null)).FirstOrDefault(value => !string.IsNullOrEmpty(value));
            var refresh = OldPreferenceKeys.Skip(4).Select(key => preferences.Get<string?>(key, null)).FirstOrDefault(value => !string.IsNullOrEmpty(value));
            if (access is not null && await LoadAsync() is null)
            {
                // The old value had no expiry or user stored with it: keep it only briefly; the API decides (401).
                await SaveAsync(new StoredSession
                {
                    AccessToken = access,
                    RefreshToken = refresh,
                    ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(5),
                    UserName = "(moved from an older version)"
                });
            }
        }
        catch (Exception)
        {
            // A failed move must not stop the app; the old values are deleted below either way.
        }

        foreach (var key in OldPreferenceKeys)
        {
            preferences.Remove(key);
        }

        preferences.Set(MigratedFlag, true);
    }

    public async Task SaveAsync(StoredSession session)
    {
        AccessToken = session.AccessToken;
        try
        {
            await secureStorage.SetAsync(SessionKey, JsonSerializer.Serialize(session));
        }
        catch (Exception)
        {
            // SC2: the session still works until the app closes; it just cannot be resumed later.
            LastProblem = "Secure storage is not available on this device, so you will need to sign in again next time.";
        }
    }

    /// <summary>
    /// Reads the stored session. SC2: when SecureStorage throws, or returns something unreadable (for example after the
    /// device's keys changed), the stored values are removed and null is returned, so the user signs in again.
    /// An expired session is removed too.
    /// </summary>
    public async Task<StoredSession?> LoadAsync()
    {
        string? json;
        try
        {
            json = await secureStorage.GetAsync(SessionKey);
        }
        catch (Exception)
        {
            await ClearAsync();
            LastProblem = "Your saved sign-in could not be read on this device. Please sign in again.";
            return null;
        }

        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        StoredSession? session;
        try
        {
            session = JsonSerializer.Deserialize<StoredSession>(json);
        }
        catch (JsonException)
        {
            session = null;
        }

        if (session is null || string.IsNullOrEmpty(session.AccessToken) || session.IsExpired)
        {
            await ClearAsync();
            return null;
        }

        AccessToken = session.AccessToken;
        return session;
    }

    public Task ClearAsync()
    {
        AccessToken = null;
        try
        {
            secureStorage.Remove(SessionKey);
        }
        catch (Exception)
        {
            try
            {
                secureStorage.RemoveAll();
            }
            catch (Exception)
            {
                // Nothing more can be done; the in-memory token is already gone.
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>Testing aid (Settings, Debug builds): a broken token in memory only, so the next call gets 401.</summary>
    public void BreakTokenForTesting() => AccessToken = "not.a.valid-token";

    public void ClearProblem() => LastProblem = null;
}
