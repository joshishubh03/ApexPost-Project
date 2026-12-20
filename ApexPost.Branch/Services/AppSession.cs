using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Who is signed in. ViewModels start and end the session; App listens and swaps the window's root page
/// (sign-in page or AppShell). Ending it for any reason, including a 401, sends the user back to sign-in.
/// </summary>
public sealed class AppSession
{
    public SignedInUser? User { get; private set; }

    public event EventHandler? Started;

    /// <summary>The argument is the message for the sign-in page ("Session expired", "You have signed out").</summary>
    public event EventHandler<string?>? Ended;

    public void Start(SignedInUser user)
    {
        User = user;
        Started?.Invoke(this, EventArgs.Empty);
    }

    public void End(string? message)
    {
        if (User is null)
        {
            return; // already ended (two calls can get 401 at the same time)
        }

        User = null;
        Ended?.Invoke(this, message);
    }
}
