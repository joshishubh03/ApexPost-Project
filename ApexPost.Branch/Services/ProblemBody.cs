using System.Text.Json;

namespace ApexPost.Branch.Services;

/// <summary>Reads an RFC 7807 ProblemDetails / ValidationProblemDetails body: title, detail and field errors.</summary>
public sealed class ProblemBody
{
    public string? Title { get; private init; }

    public string? Detail { get; private init; }

    /// <summary>Field errors keyed by the field name in lower case ("weightkg"; "$.weightKg" becomes "weightkg").</summary>
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; private init; } = new Dictionary<string, string[]>();

    public static ProblemBody Parse(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return new ProblemBody();
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new ProblemBody();
            }

            var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("errors", out var errorsElement) && errorsElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in errorsElement.EnumerateObject())
                {
                    var messages = field.Value.ValueKind == JsonValueKind.Array
                        ? field.Value.EnumerateArray().Select(message => message.ToString()).ToArray()
                        : [field.Value.ToString()];
                    var key = NormalizeKey(field.Name);
                    errors[key] = errors.TryGetValue(key, out var existing) ? [.. existing, .. messages] : messages;
                }
            }

            return new ProblemBody
            {
                Title = ReadString(root, "title"),
                Detail = ReadString(root, "detail"),
                FieldErrors = errors
            };
        }
        catch (JsonException)
        {
            return new ProblemBody(); // not JSON (for example a proxy's HTML page)
        }
    }

    /// <summary>"$.weightKg", "WeightKg" and "request.weightKg" all become "weightkg".</summary>
    public static string NormalizeKey(string key)
    {
        var last = key.Split('.', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? key;
        return last.Trim('$', '[', ']', ' ').ToLowerInvariant();
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
