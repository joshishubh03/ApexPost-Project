using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace ApexPost.Observability;

/// <summary>
/// One place that sets up structured logging (Serilog) and telemetry (OpenTelemetry) for an ApexPost web host.
/// Conventions are documented in OBSERVABILITY.md.
/// </summary>
public static class ObservabilityExtensions
{
    /// <summary>Console output: one readable line per event, with the IDs needed to find the same request in the trace view.</summary>
    public const string ConsoleTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} | trace={TraceId} corr={CorrelationId} user={UserId}{NewLine}{Exception}";

    /// <summary>
    /// Registers Serilog (Console + rolling JSON file, levels from the "Serilog" configuration section, sensitive-data
    /// masking) and OpenTelemetry tracing and metrics. Traces and metrics are exported over OTLP only when
    /// Observability:Otlp:Endpoint is set (the Development settings point at the local Aspire dashboard).
    /// </summary>
    /// <param name="builder">The web application builder.</param>
    /// <param name="serviceName">Service name shown in logs and in the trace view, for example "ApexPost.Api".</param>
    /// <param name="telemetrySources">Extra ActivitySource / Meter names to collect (custom spans and metrics).</param>
    public static WebApplicationBuilder AddApexPostObservability(
        this WebApplicationBuilder builder,
        string serviceName,
        params string[] telemetrySources)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        // The callback runs when the host is built, so it sees the final configuration (including test overrides).
        builder.Services.AddSerilog((services, logger) => ConfigureLogger(
            logger,
            services.GetRequiredService<IConfiguration>(),
            services.GetRequiredService<IHostEnvironment>(),
            serviceName));

        AddTelemetry(builder, serviceName, telemetrySources);
        return builder;
    }

    /// <summary>
    /// Shared logger configuration: minimum levels and overrides come from configuration; enrichers add the service,
    /// machine, environment, correlation and user IDs; the masking enricher runs last so it sees every property.
    /// </summary>
    public static LoggerConfiguration ConfigureLogger(
        LoggerConfiguration logger,
        IConfiguration configuration,
        IHostEnvironment environment,
        string serviceName)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        logger
            .MinimumLevel.Information()
            .ReadFrom.Configuration(configuration)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", serviceName)
            .Enrich.WithProperty("MachineName", Environment.MachineName)
            .Enrich.WithProperty("EnvironmentName", environment.EnvironmentName)
            .Enrich.With(new SensitiveDataMaskingEnricher())
            .WriteTo.Console(outputTemplate: ConsoleTemplate);

        // Test hosts write no files: every run would otherwise leave log files in the project folders.
        var fileEnabled = configuration.GetValue("Observability:File:Enabled", true) && !environment.IsEnvironment("Testing");
        if (fileEnabled)
        {
            var path = configuration["Observability:File:Path"] ?? Path.Combine("logs", $"{serviceName.ToLowerInvariant()}-.log");
            logger.WriteTo.File(
                new CompactJsonFormatter(),
                path,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: configuration.GetValue("Observability:File:RetainedFileCountLimit", 7),
                shared: true);
        }

        return logger;
    }

    /// <summary>
    /// UseSerilogRequestLogging: one summary event per request (method, path without the query string, status,
    /// elapsed time) enriched with the correlation, user and courier IDs. Health checks are logged at Verbose.
    /// </summary>
    public static IApplicationBuilder UseApexPostRequestLogging(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0} ms";
            options.GetLevel = (context, _, exception) => exception is not null || context.Response.StatusCode >= 500
                ? LogEventLevel.Error
                : context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase)
                    ? LogEventLevel.Verbose
                    : LogEventLevel.Information;
            options.EnrichDiagnosticContext = (diagnostics, context) =>
            {
                diagnostics.Set("CorrelationId", CorrelationIdMiddleware.GetCorrelationId(context) ?? context.TraceIdentifier);
                diagnostics.Set("UserId", UserLogContextMiddleware.GetUserId(context.User));
                if (UserLogContextMiddleware.GetCourierId(context.User) is { } courierId)
                {
                    diagnostics.Set("CourierId", courierId);
                }

                diagnostics.Set("Endpoint", context.GetEndpoint()?.DisplayName ?? "(none)");
            };
        });
    }

    private static void AddTelemetry(WebApplicationBuilder builder, string serviceName, string[] telemetrySources)
    {
        var otlpEndpoint = builder.Configuration["Observability:Otlp:Endpoint"];
        var exportOtlp = Uri.TryCreate(otlpEndpoint, UriKind.Absolute, out var endpoint);
        var version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "0.0.0";

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(serviceName: serviceName, serviceVersion: version)
                .AddAttributes([new KeyValuePair<string, object>("deployment.environment.name", builder.Environment.EnvironmentName)]))
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(telemetrySources)
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        options.RecordException = true;
                        options.Filter = context => !context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);
                    })
                    .AddHttpClientInstrumentation()
                    .AddSqlClientInstrumentation();

                if (exportOtlp)
                {
                    tracing.AddOtlpExporter(options => options.Endpoint = endpoint!);
                }
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter(telemetrySources)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation();

                if (exportOtlp)
                {
                    metrics.AddOtlpExporter(options => options.Endpoint = endpoint!);
                }
            });
    }
}
