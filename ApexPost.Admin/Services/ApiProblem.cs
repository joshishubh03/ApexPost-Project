using System.Text.Json;
using ApexPost.Client;

namespace ApexPost.Admin.Services;

/// <summary>
/// An API error turned into something the admin can act on (Week 6 B3). Reads RFC 7807 Problem Details and
/// ValidationProblemDetails bodies (title, detail, errors, traceId) whatever the status code.
/// </summary>
public sealed record ApiProblem(
    int StatusCode,
    string Title,
    string? Detail,
    IReadOnlyDictionary<string, string[]> FieldErrors,
    string? TraceId)
{
    public const string UnreachableMessage = "The ApexPost API cannot be reached. Check that it is running, then try again.";

    private static readonly IReadOnlyDictionary<string, string[]> NoFieldErrors = new Dictionary<string, string[]>();

    /// <summary>The API did not answer (not started, network down or timed out).</summary>
    public static ApiProblem Unreachable { get; } = new(0, "API unreachable", UnreachableMessage, NoFieldErrors, null);

    /// <summary>One clear sentence for the alert, chosen by status code.</summary>
    public string UserMessage => StatusCode switch
    {
        0 => UnreachableMessage,
        >= 200 and < 300 => "The API accepted the request, but the panel could not read its answer. Refresh the page to see the current data.",
        400 => "Some values are not valid. Correct the highlighted fields and try again.",
        401 => "Your session has expired. Sign in again.",
        403 => "Your account is not allowed to do this.",
        404 => "That item was not found. It may have been deleted.",
        409 => "This change conflicts with the current state of the data.",
        429 => "Too many requests. Wait a moment and try again.",
        >= 500 => "The API had an unexpected problem. Try again, and quote the reference below if it keeps happening.",
        _ => $"The API rejected the request (HTTP {StatusCode})."
    };

    public static ApiProblem FromException(ApexPostApiException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return FromResponse(exception.StatusCode, exception.Response);
    }

    /// <summary>Parses a Problem Details body; a missing or non-JSON body still gives a usable problem.</summary>
    public static ApiProblem FromResponse(int statusCode, string? body)
    {
        var title = DefaultTitle(statusCode);
        string? detail = null;
        string? traceId = null;
        var fieldErrors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    title = ReadString(root, "title") ?? title;
                    detail = ReadString(root, "detail");
                    traceId = ReadString(root, "traceId");

                    if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var field in errors.EnumerateObject())
                        {
                            fieldErrors[field.Name] = field.Value.ValueKind == JsonValueKind.Array
                                ? field.Value.EnumerateArray().Select(message => message.ToString()).ToArray()
                                : [field.Value.ToString()];
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Not JSON (for example an HTML error page from a proxy): keep the status-based title.
            }
        }

        return new ApiProblem(statusCode, title, detail, fieldErrors, traceId);
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string DefaultTitle(int statusCode) => statusCode switch
    {
        400 => "Validation failed",
        401 => "Not signed in",
        403 => "Forbidden",
        404 => "Not found",
        409 => "Conflict",
        _ => "Request failed"
    };
}
