using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ApexPost.IntegrationTests.Infrastructure;

/// <summary>
/// Week 6 A2 regression tests for the repository itself. They guard the four SAST categories reviewed in
/// SECURITY-FINDINGS.md, so a regression fails the build instead of waiting for the next scan:
/// patched packages stay patched, configuration and source code carry no secrets, no view renders raw HTML, and no
/// SQL is built by concatenating or interpolating strings. (Token storage is guarded in the unit tests.)
/// </summary>
public sealed partial class SecurityConfigurationTests
{
    // Each minimum is the first version without the advisory recorded in SECURITY-FINDINGS.md.
    public static TheoryData<string, string> PatchedPackages => new()
    {
        { "Microsoft.Bcl.Cryptography", "10.0.16" },          // GHSA-jhxf-6qff-p2jg (F-01)
        { "OpenTelemetry.Exporter.OpenTelemetryProtocol", "1.15.3" }, // GHSA-g94r-2vxg-569j and others (F-02)
        { "OpenTelemetry.Extensions.Hosting", "1.15.3" },
        { "OpenTelemetry.Api", "1.15.3" }
    };

    [Theory]
    [MemberData(nameof(PatchedPackages))]
    public void A_package_with_a_known_advisory_stays_on_its_patched_version(string package, string minimum)
    {
        var versions = PackageReferences()
            .Where(reference => string.Equals(reference.Name, package, StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.NotEmpty(versions);
        Assert.All(versions, reference => Assert.True(
            Version.Parse(reference.Version.Split('-')[0]) >= Version.Parse(minimum),
            $"{reference.File}: {package} {reference.Version} is below the patched version {minimum}."));
    }

    [Fact]
    public void Committed_configuration_files_contain_no_secrets()
    {
        var root = RepositoryRoot();
        var files = Directory.EnumerateFiles(root, "appsettings*.json", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path))
            .ToList();
        Assert.NotEmpty(files);

        var problems = new List<string>();
        foreach (var file in files)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            CollectSecrets(document.RootElement, Path.GetRelativePath(root, file), problems);
        }

        Assert.True(problems.Count == 0, "Secrets found in committed configuration:" + Environment.NewLine +
                                         string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Source_code_contains_no_hardcoded_credentials()
    {
        var problems = SourceLines(HardcodedCredential(), "*.cs");

        Assert.True(problems.Count == 0, "Hard-coded credentials found (use User Secrets or environment variables):" +
                                         Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Views_and_components_never_render_raw_html()
    {
        var problems = SourceLines(RawHtml(), "*.cshtml", "*.razor", "*.cs");

        Assert.True(problems.Count == 0, "Raw HTML output found (let Razor encode it):" + Environment.NewLine +
                                         string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Sql_is_never_built_by_concatenating_or_interpolating_strings()
    {
        var problems = SourceLines(StringBuiltSql(), "*.cs");

        Assert.True(problems.Count == 0, "String-built SQL found (use parameters or FormattableString APIs):" +
                                         Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    // Production source only: test projects hold fictional test credentials on purpose, generated code is excluded.
    private static List<string> SourceLines(Regex pattern, params string[] searchPatterns)
    {
        var root = RepositoryRoot();
        var testProjects = new[] { "ApexPost.UnitTests", "ApexPost.IntegrationTests", "ApexPost.Specs" };
        var problems = new List<string>();
        foreach (var file in searchPatterns.SelectMany(searchPattern =>
                     Directory.EnumerateFiles(root, searchPattern, SearchOption.AllDirectories)))
        {
            var relative = Path.GetRelativePath(root, file);
            var firstFolder = relative.Split(Path.DirectorySeparatorChar)[0];
            if (IsBuildOutput(file) || testProjects.Contains(firstFolder) ||
                relative.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                relative.Contains($"{Path.DirectorySeparatorChar}Generated{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            var lineNumber = 0;
            foreach (var line in File.ReadLines(file))
            {
                lineNumber++;
                if (pattern.IsMatch(line))
                {
                    problems.Add($"{relative}({lineNumber})");
                }
            }
        }

        return problems;
    }

    private static void CollectSecrets(JsonElement element, string path, List<string> problems)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var childPath = $"{path}:{property.Name}";
                    if (property.Value.ValueKind == JsonValueKind.String &&
                        IsSecret(property.Name, property.Value.GetString() ?? string.Empty))
                    {
                        problems.Add(childPath);
                    }

                    CollectSecrets(property.Value, childPath, problems);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    CollectSecrets(item, $"{path}[{index++}]", problems);
                }

                break;
        }
    }

    private static bool IsSecret(string name, string value) =>
        value.Length > 0 && (SecretName().IsMatch(name) || SecretValue().IsMatch(value));

    // A non-empty value under a secret-looking name, or a value that looks like a credential wherever it is.
    [GeneratedRegex("password|secret|apikey|api_key|signingkey|privatekey|connectionstring|^key$", RegexOptions.IgnoreCase)]
    private static partial Regex SecretName();

    [GeneratedRegex(@"(password|pwd)\s*=|eyJ[A-Za-z0-9_-]{10,}\.|squ_[0-9a-f]{20,}|AccountKey=", RegexOptions.IgnoreCase)]
    private static partial Regex SecretValue();

    // A password inside a connection-string literal, or a literal assigned to a password/secret/key identifier.
    [GeneratedRegex(@"""[^""]*(password|pwd)\s*=\s*[^;""]+|\b\w*(password|secret|signingkey|apikey|pwd)\s*=\s*""[^""]{6,}""", RegexOptions.IgnoreCase)]
    private static partial Regex HardcodedCredential();

    [GeneratedRegex(@"Html\.Raw\(|\(MarkupString\)|new\s+MarkupString\(")]
    private static partial Regex RawHtml();

    [GeneratedRegex(@"(CommandText\s*=|FromSqlRaw\s*\(|ExecuteSqlRaw\w*\s*\(|SqlQueryRaw\s*<[^>]*>\s*\()\s*(\$@?""|@?""[^""]*""\s*\+)")]
    private static partial Regex StringBuiltSql();

    private static IEnumerable<(string File, string Name, string Version)> PackageReferences()
    {
        var root = RepositoryRoot();
        return Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path))
            .SelectMany(file => XDocument.Load(file).Descendants("PackageReference")
                .Select(reference => (
                    File: Path.GetRelativePath(root, file),
                    Name: (string?)reference.Attribute("Include") ?? string.Empty,
                    Version: (string?)reference.Attribute("Version") ?? string.Empty)))
            .Where(reference => reference.Version.Length > 0 && !reference.Version.StartsWith("$(", StringComparison.Ordinal));
    }

    private static bool IsBuildOutput(string path)
    {
        var separator = Path.DirectorySeparatorChar;
        return path.Contains($"{separator}bin{separator}", StringComparison.Ordinal) ||
               path.Contains($"{separator}obj{separator}", StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ApexPost.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new DirectoryNotFoundException("ApexPost.slnx was not found above the test output folder.");
    }
}
