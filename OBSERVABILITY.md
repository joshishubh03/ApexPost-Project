# Observability (Week 6 A5)

ApexPost.Api and ApexPost.Web share one setup in **ApexPost.Observability**: Serilog for structured logs and
OpenTelemetry for traces and metrics. The admin panel (Part B) uses the same project.

## 1. Logging conventions

| Rule | How it is done |
|---|---|
| Message templates, never string interpolation | `logger.LogInformation("Uploaded {Accepted} scans for {TrackingNumber}", accepted, trackingNumber)` - each value becomes a searchable property |
| One summary line per request | `UseSerilogRequestLogging` (`UseApexPostRequestLogging()`): method, **path without the query string**, status code, elapsed ms |
| Correlation | `CorrelationIdMiddleware`: a caller-supplied GUID in `X-Correlation-ID` is kept, otherwise the **W3C trace ID** is used, and the ID is returned in the `X-Correlation-ID` response header |
| Who did it | `UserLogContextMiddleware` adds `UserId` (the JWT `sub` or the staff GUID) and `CourierId` - opaque IDs only |
| Where it ran | enrichers add `Application`, `MachineName` and `EnvironmentName` |
| Trace link | every event carries `TraceId` / `SpanId` (Serilog reads `Activity.Current`), so a log line and its trace share one ID |
| Levels | `Serilog:MinimumLevel` in appsettings: Default `Information`; `Microsoft.AspNetCore`, `Microsoft.EntityFrameworkCore`, `System.Net.Http.HttpClient` overridden to `Warning`; health checks at `Verbose` |

### Sinks

| Sink | Format | Where |
|---|---|---|
| Console | one readable line: `[time level] message \| trace=… corr=… user=…` | always |
| Rolling file | compact JSON (CLEF), one file per day, 7 days kept | `logs/apexpost-api-YYYYMMDD.log`, `logs/apexpost-web-YYYYMMDD.log`; off in test hosts; `logs/` is git-ignored |

## 2. What is never logged

| Never logged | Protection |
|---|---|
| Passwords, JWTs, API keys, signing keys, connection strings, cookies | Not passed to loggers by our code; `SensitiveDataMaskingEnricher` replaces any property whose name matches (password, token, apikey, authorization, secret, signingkey, connectionstring, cookie) with `***`, including inside destructured objects |
| A token hidden in free text (for example an `Authorization` header in an exception message) | The enricher masks any `Bearer …` value and anything shaped like a JWT (`eyJ….….…`) in every string property |
| Personal data: recipient names, phone numbers, e-mail, addresses, signature names, identity documents | Same enricher (recipient, phone, email, addressline, signature, fullname, identitydocument); logs carry tracking numbers and opaque IDs instead |
| Query strings | Request logging records `RequestPath` only, so `?token=` style values never reach the log |

**Proof:** `ApexPost.UnitTests/Observability/SensitiveDataMaskingTests.cs` logs a password, a JWT, an API key, a
destructured login object and a `Bearer` header through the enricher and asserts that none of the values reach the
sink. Log sample from the rolling JSON file (`a5-masking.png`): a sign-in attempt whose user name was the text
`Bearer Fake-Demo-Token.abc123.def456`. The token never reaches the file:

```json
{"@t":"2026-12-14T16:46:56.4421809Z","@mt":"Failed sign-in for {UserName}","@l":"Warning","@tr":"8ba89626190ebdb2b0722bdee3c84468","@sp":"a8f956ce35f4804b","UserName":"Bearer ***","SourceContext":"ApexPost.Api.Auth","RequestPath":"/api/auth/token","CourierId":null,"UserId":"anonymous","CorrelationId":"8ba89626190ebdb2b0722bdee3c84468","Application":"ApexPost.Api","EnvironmentName":"Development"}
```

(`RequestId`, `ConnectionId` and `MachineName` left out here for width.)

## 3. Telemetry (OpenTelemetry)

| Signal | Source |
|---|---|
| Incoming requests | `AddAspNetCoreInstrumentation` (exceptions recorded, `/health` filtered out) |
| HTTP dependencies | `AddHttpClientInstrumentation` (the admin panel and courier client calls) |
| SQL dependencies | `AddSqlClientInstrumentation` (every EF Core command) |
| Custom span | `ApexPostDiagnostics.ActivitySource` → span **`UploadScans`** with tags tracking number, batch size, accepted, duplicates, rejected |
| Custom metrics | `apexpost.scans.uploaded` (counter, tag `outcome` = accepted / duplicate / rejected) and `apexpost.scans.batch_size` (histogram) |
| Export | OTLP to `Observability:Otlp:Endpoint` - `http://localhost:4317` in Development, empty (off) elsewhere |

### Run the dashboard

```powershell
./scripts/start-telemetry-dashboard.ps1      # Aspire dashboard in Docker, UI on http://localhost:18888
dotnet run --project ApexPost.Api --launch-profile https
```

## 4. Distributed trace: one request across components

1. Get a token: `GET https://localhost:7301/dev/token?roles=Admin,Courier&courierId=courier-007`
2. Send a request with your own W3C header so the ID is easy to find:
   `traceparent: 00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01`
   with `POST /api/v2/shipments/{trackingNumber}/scans`.
3. **Trace view** (dashboard → Traces): trace `4bf92f35…` shows `POST api/v{version}/shipments/{trackingNumber}/scans`
   → the custom `UploadScans` span → the SQL spans for the reads and the insert.
4. **Logs:** the console and JSON log lines for that request show `trace=4bf92f3577b34da6a3ce929d0e0e4736`.
5. **Error bodies:** every Problem Details response includes `traceId`, so a user can quote it.

The admin panel (Part B) calls the API through `HttpClient`, which sends `traceparent` automatically, so the same view
shows **Admin panel → API → SQL** as one trace.

## 5. Configuration

```json
"Serilog": {
  "MinimumLevel": {
    "Default": "Information",
    "Override": {
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore": "Warning",
      "System.Net.Http.HttpClient": "Warning"
    }
  }
},
"Observability": {
  "File": { "Enabled": true, "Path": "logs/apexpost-api-.log", "RetainedFileCountLimit": 7 },
  "Otlp": { "Endpoint": "" }
}
```

## 6. Screenshots (`docs/week6/`)

| Evidence | File |
|---|---|
| Structured log (console and JSON file) | `docs/week6/a5-structured-log.png` |
| Masked values in a log line | `docs/week6/a5-masking.png` |
| Distributed trace with the custom span and SQL spans | `docs/week6/a5-trace.png` |
| Same trace ID in the log line | `docs/week6/a5-trace-id-in-logs.png` |
| Custom metric `apexpost.scans.uploaded` | `docs/week6/a5-metric.png` |
