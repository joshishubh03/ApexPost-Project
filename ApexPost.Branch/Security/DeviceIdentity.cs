namespace ApexPost.Branch.Security;

/// <summary>
/// Week 10 (SC3): one device id (a GUID) created on first launch and kept in SecureStorage. It is sent as X-Device-Id
/// with every outbox request, so SQL Server records which device sent each change. Settings shows the last 6 characters.
/// </summary>
public sealed class DeviceIdentity(ISecureStorage secureStorage)
{
    private const string Key = "apexpost.device-id";
    private string? deviceId;

    public DeviceIdentity()
        : this(SecureStorage.Default)
    {
    }

    public async Task<string> GetAsync()
    {
        if (deviceId is not null)
        {
            return deviceId;
        }

        try
        {
            var stored = await secureStorage.GetAsync(Key);
            if (Guid.TryParse(stored, out _))
            {
                return deviceId = stored!;
            }

            deviceId = Guid.NewGuid().ToString();
            await secureStorage.SetAsync(Key, deviceId);
        }
        catch (Exception)
        {
            // SC2: SecureStorage failed; use a new id for this run rather than crash. Outbox entries keep working.
            deviceId ??= Guid.NewGuid().ToString();
        }

        return deviceId;
    }

    /// <summary>"…a1b2c3" for Settings.</summary>
    public async Task<string> GetShortAsync()
    {
        var id = await GetAsync();
        return "…" + id[^6..];
    }
}
