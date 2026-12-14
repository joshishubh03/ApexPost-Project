namespace ApexPost.Infrastructure.VulnDemo;

/// <summary>
/// WEEK 6 A2 DEMO (branch week6-vuln-demo only, never merged). DELIBERATELY VULNERABLE: hard-coded secrets.
/// Both values are fictional and were never used anywhere; they exist only so the scanners have something to find.
/// </summary>
public static class DemoCredentials
{
    public const string ReportingConnectionString =
        "Server=localhost;Database=ApexPostDemo;User Id=apexpost_report;Password=Demo-Only-Passw0rd!;TrustServerCertificate=True";

    public const string JwtSigningKey = "demo-only-jwt-signing-key-4f9c2a7e1b8d6c3f5a0e9d2b7c4f1a8e";
}
