using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;

namespace ApexPost.Observability;

/// <summary>
/// Last line of defence for sensitive data in logs (Week 6 A5). Runs as the final Serilog enricher, so it sees every
/// property, including those added by request logging and the log context:
/// <list type="bullet">
/// <item>a property whose name looks sensitive (password, token, API key, signature, phone, ...) is replaced by ***,
/// also inside destructured objects ({@Login}), dictionaries and lists;</item>
/// <item>any string value that contains a JWT or a "Bearer ..." header is masked, whatever the property is called.</item>
/// </list>
/// Code should still never pass secrets to a logger; this only stops mistakes from reaching a sink.
/// </summary>
public sealed partial class SensitiveDataMaskingEnricher : ILogEventEnricher
{
    public const string Mask = "***";

    private static readonly ScalarValue MaskedValue = new(Mask);

    // Compared after removing '-', '_' and '.' and lower-casing, so "api_key", "X-API-Key" and "ApiKey" all match.
    private static readonly string[] SensitiveNameFragments =
    [
        "password", "passwd", "secret", "token", "apikey", "authorization", "cookie", "signingkey",
        "connectionstring", "signature", "identitydocument", "documentnumber", "phone", "email", "recipient",
        "addressline", "fullname", "dateofbirth"
    ];

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);

        // Collect first: the property dictionary must not change while it is being enumerated.
        var replacements = new List<LogEventProperty>();
        foreach (var (name, value) in logEvent.Properties)
        {
            var masked = IsSensitiveName(name) ? MaskedValue : MaskValue(value);
            if (!ReferenceEquals(masked, value))
            {
                replacements.Add(new LogEventProperty(name, masked));
            }
        }

        foreach (var property in replacements)
        {
            logEvent.AddOrUpdateProperty(property);
        }
    }

    /// <summary>True when a property, field or header name suggests a secret or personal data.</summary>
    public static bool IsSensitiveName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var normalized = name.Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace(".", string.Empty, StringComparison.Ordinal);

        return SensitiveNameFragments.Any(fragment => normalized.Contains(fragment, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Masks bearer tokens and JWTs inside free text, for example an exception message or a header value.</summary>
    public static string MaskTokens(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var withoutBearer = BearerPattern().Replace(text, "Bearer " + Mask);
        return JwtPattern().Replace(withoutBearer, Mask);
    }

    // Returns the same instance when nothing changed, so untouched properties are not re-added.
    private static LogEventPropertyValue MaskValue(LogEventPropertyValue value)
    {
        switch (value)
        {
            case ScalarValue { Value: string text }:
                var masked = MaskTokens(text);
                return string.Equals(masked, text, StringComparison.Ordinal) ? value : new ScalarValue(masked);

            case StructureValue structure:
                var properties = structure.Properties
                    .Select(property => new LogEventProperty(
                        property.Name,
                        IsSensitiveName(property.Name) ? MaskedValue : MaskValue(property.Value)))
                    .ToArray();
                return properties.Where((property, index) => !ReferenceEquals(property.Value, structure.Properties[index].Value)).Any()
                    ? new StructureValue(properties, structure.TypeTag)
                    : value;

            case SequenceValue sequence:
                var elements = sequence.Elements.Select(MaskValue).ToArray();
                return elements.Where((element, index) => !ReferenceEquals(element, sequence.Elements[index])).Any()
                    ? new SequenceValue(elements)
                    : value;

            case DictionaryValue dictionary:
                var changed = false;
                var entries = new List<KeyValuePair<ScalarValue, LogEventPropertyValue>>();
                foreach (var (key, entryValue) in dictionary.Elements)
                {
                    var maskedEntry = IsSensitiveName(key.Value?.ToString()) ? MaskedValue : MaskValue(entryValue);
                    changed |= !ReferenceEquals(maskedEntry, entryValue);
                    entries.Add(new KeyValuePair<ScalarValue, LogEventPropertyValue>(key, maskedEntry));
                }

                return changed ? new DictionaryValue(entries) : value;

            default:
                return value;
        }
    }

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-_\.=+/]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex BearerPattern();

    [GeneratedRegex(@"eyJ[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]*", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex JwtPattern();
}
