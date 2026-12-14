using ApexPost.Admin.Services;
using ApexPost.Client;
using Microsoft.AspNetCore.Components;

namespace ApexPost.Admin.Components.Shared;

/// <summary>
/// Base for every admin page that calls the API. Turns API failures into an <see cref="ApiProblem"/> for the page to
/// show, and sends the admin back to sign-in when the API answers 401 (token expired or revoked).
/// </summary>
public abstract class AdminPageBase : ComponentBase
{
    [Inject]
    protected AdminApi Api { get; set; } = default!;

    [Inject]
    protected NavigationManager Navigation { get; set; } = default!;

    protected ApiProblem? Problem { get; set; }

    protected bool Busy { get; private set; }

    protected async Task<T?> CallAsync<T>(Func<IApexPostApiClient, Task<T>> call)
        where T : class
    {
        T? result = null;
        await RunAsync(async client => result = await call(client));
        return result;
    }

    protected Task<bool> CallAsync(Func<IApexPostApiClient, Task> call) => RunAsync(call);

    private async Task<bool> RunAsync(Func<IApexPostApiClient, Task> call)
    {
        Problem = null;
        Busy = true;
        try
        {
            var client = await Api.CreateClientAsync();
            await call(client);
            return true;
        }
        catch (ApexPostApiException exception)
        {
            Problem = ApiProblem.FromException(exception);
            if (Problem.StatusCode == 401)
            {
                RedirectToSignIn(expired: true);
            }

            return false;
        }
        catch (HttpRequestException)
        {
            Problem = ApiProblem.Unreachable;
            return false;
        }
        catch (TaskCanceledException)
        {
            Problem = ApiProblem.Unreachable;
            return false;
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>Full page load to the static sign-in page, which clears the old cookie and explains why.</summary>
    protected void RedirectToSignIn(bool expired)
    {
        var returnUrl = "/" + Navigation.ToBaseRelativePath(Navigation.Uri);
        Navigation.NavigateTo(
            $"account/login?expired={(expired ? "true" : "false")}&returnUrl={Uri.EscapeDataString(returnUrl)}",
            forceLoad: true);
    }
}
