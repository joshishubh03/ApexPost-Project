namespace ApexPost.Branch.Services;

/// <summary>
/// Vibration after a scan (Part F): a short buzz when a scan is accepted, a longer one when it is rejected. Only where
/// the device can vibrate (Android); the colour flash on screen works everywhere.
/// </summary>
public sealed class ScanFeedbackService
{
    public void Accepted() => Vibrate(TimeSpan.FromMilliseconds(60));

    public void Rejected() => Vibrate(TimeSpan.FromMilliseconds(350));

    private static void Vibrate(TimeSpan duration)
    {
        try
        {
            if (Vibration.Default.IsSupported)
            {
                Vibration.Default.Vibrate(duration);
            }
        }
        catch (Exception)
        {
            // Feedback is optional; never fail a scan because of it.
        }
    }
}
