namespace ApexPost.Branch.Push;

/// <summary>Windows: Plugin.Firebase has no Windows support, so every Firebase feature is off and Settings says why.</summary>
public sealed partial class PushService
{
    private partial bool PlatformIsSupported => false;

    private partial void PlatformCreateChannels()
    {
    }

    private partial void PlatformAttachEvents()
    {
    }

    private partial Task PlatformCheckIfValidAsync() => Task.CompletedTask;

    private partial Task<string?> PlatformGetTokenAsync() => Task.FromResult<string?>(null);

    private partial Task PlatformSubscribeAsync(string topic) => Task.CompletedTask;

    private partial Task PlatformUnsubscribeAsync(string topic) => Task.CompletedTask;
}
