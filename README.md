# ApexPost Logistics - Week 3 (SQL Server + EF Core 10), Week 4 (courier offline -> API -> mobile app) and Week 5 (testing strategy)

ApexPost is a branch counter system: product sales, stock, shipping, money orders with identity checks, and
reporting. **Week 4** (Parts A-D) is described in the [Week 4 section](#week-4-courier-offline---api---mobile-app)
below, and the **Week 5** testing strategy in the [Week 5 section](#week-5-testing-strategy). In Week 3, SQL Server becomes the system of record:

- EF Core 10 maps a 3NF schema (20 tables) with migrations.
- Three stored procedures handle the set-based work.
- The application runs on Repository + Unit of Work with optimistic concurrency.
- Index choices are backed by measured execution plans.

In Week 3 Couchbase was out of scope. Week 4 Part A adds Couchbase Lite, but only on the courier device
(`ApexPost.Courier.Offline`). SQL Server stays the server's system of record.

| Document | What it covers |
|---|---|
| [DESIGN.md](DESIGN.md) | Layers, ER diagram, normalization, delete behaviours, data access rules, SOLID |
| [PERFORMANCE.md](PERFORMANCE.md) | Workloads, indexes, before/after plans and numbers, write overhead, SARGability, statistics |
| [docs/sql-transactions-and-concurrency.md](docs/sql-transactions-and-concurrency.md) | T-SQL transaction, blocking demo output, isolation level, deadlock avoidance |
| [docs/generated-sql-samples.md](docs/generated-sql-samples.md) | SQL that EF Core generated for the main queries (`ToQueryString`) |
| [docs/adr/](docs/adr/) | Architecture decisions; 0041-0049 are the Week 3 ones, 0051-0054 the Week 4 ones |
| [OFFLINE-DESIGN.md](OFFLINE-DESIGN.md) | Week 4 Part A: save locally first, conflicts, one process per embedded database |
| [API-NOTES.md](API-NOTES.md) / [VERSIONING.md](VERSIONING.md) | Week 4 Parts B-C: endpoints and status codes, v1/v2 changes and the v1 sunset plan |
| [SECURITY.md](SECURITY.md) / [RESILIENCE.md](RESILIENCE.md) | Week 4 Part D: JWT, roles, API keys, OAuth2, TLS/HSTS; retry, circuit breaker and timeout values |
| [docs/ASSESSMENT-EVIDENCE.md](docs/ASSESSMENT-EVIDENCE.md) | Week 4 requirement -> evidence map |
| [TESTING-STRATEGY.md](TESTING-STRATEGY.md) | Week 5: risk map, test pyramid, xUnit choice, review of every existing test, data access strategy, reflection |
| [TDD-LOG.md](TDD-LOG.md) / [COPILOT-LOG.md](COPILOT-LOG.md) | Week 5: the stale-scan rule built Red -> Green -> Refactor; Copilot prompts and review decisions |

## Solution layout

```
ApexPost.Domain          entities, value objects (Sku, BranchCode, Money, Weight, IdentityDocumentMask), invariants
ApexPost.Application     use-case services, ports (IUnitOfWork, repositories, IReportingQueries, IAuditStore), DTOs
ApexPost.Infrastructure  Persistence/ (ApexPostDbContext, Configurations/, Migrations/, Repositories/, Queries/,
                         StoredProcedures/, EfUnitOfWork, EfAuditStore), Seed/
ApexPost.Web             MVC controllers + views, reports API, Problem Details, audit filter, composition root
ApexPost.UnitTests       unit tests (no I/O): domain, validation, services with Moq/fakes, typed API client
ApexPost.IntegrationTests SQL Server, WebApplicationFactory (MVC + API), EF model/migrations, Couchbase Lite
ApexPost.Specs           Reqnroll BDD scenarios (business language)
sql/                     schema script, procedures, report queries, transaction + blocking demos, perf data/workloads
scripts/                 measure-performance.ps1, run-blocking-demo.ps1
```

## Prerequisites

- .NET 10 SDK
- SQL Server 2019 or later. LocalDB (`(localdb)\MSSQLLocalDB`, installed with Visual Studio) is enough to run the app and the tests.
- EF Core CLI: `dotnet tool install --global dotnet-ef` (or `dotnet tool update --global dotnet-ef`)
- Optional: `sqlcmd`, used by the scripts in `scripts/`

## 1. Configure secrets (never in appsettings)

`appsettings.json` contains no connection string and no passwords. Set them with user-secrets for `ApexPost.Web`.
The EF CLI design-time factory reads the same values.

```powershell
cd <repo root>
# connection string (LocalDB shown; for a full instance use Server=localhost)
dotnet user-secrets set "ConnectionStrings:ApexPostDb" "Server=(localdb)\MSSQLLocalDB;Database=ApexPostDb;Trusted_Connection=True;TrustServerCertificate=True" --project ApexPost.Web

# password used by the Development seeder for every demo account
dotnet user-secrets set "DemoData:Password" "CounterDemo!2026" --project ApexPost.Web

# optional: partner API key for /api/partner/* (stored hashed in memory, compared in constant time)
dotnet user-secrets set "PartnerApi:Partners:demo-partner" "<a long random key>" --project ApexPost.Web

# optional: only when using a real courier tracking provider instead of the simulator
dotnet user-secrets set "CourierTracking:ApiKey" "<provider key>" --project ApexPost.Web
```

In a deployment, use environment variables instead, for example `ConnectionStrings__ApexPostDb`. The legacy
`APEXPOST_DB_CONNECTION` variable is also read.

## 2. Create the database (migrations)

```powershell
dotnet ef database update --project ApexPost.Infrastructure --startup-project ApexPost.Web --context ApexPost.Infrastructure.Persistence.ApexPostDbContext
```

This creates `ApexPostDb` with all tables, constraints, indexes and the three stored procedures
(`usp_DailyBranchSales`, `usp_LowStockReport`, `usp_AdjustStock`).

In Development, `Persistence:ApplyMigrationsOnStartup` is `true`, so `dotnet run` also migrates. Outside
Development it is `false` and migrations are applied as a deployment step, using the script below.

- **Idempotent script (for DBAs / CI):**
  ```powershell
  dotnet ef migrations script --idempotent --project ApexPost.Infrastructure --startup-project ApexPost.Web --context ApexPost.Infrastructure.Persistence.ApexPostDbContext --output sql/ApexPostDb_schema.sql
  ```
- **New migration after a model change:**
  ```powershell
  dotnet ef migrations add <Name> --project ApexPost.Infrastructure --startup-project ApexPost.Web --context ApexPost.Infrastructure.Persistence.ApexPostDbContext --output-dir Persistence/Migrations
  ```
- **Upgrading an old Week 2 database:** migration `Week3SchemaCompliance` moves shipping data into the new
  `Shipments` table before dropping the old columns. Back up first. If the database was created by the removed
  legacy `Data` context, drop it and recreate it from the migrations.

## 3. Run

```powershell
dotnet build ApexPost.slnx
dotnet run --project ApexPost.Web
```

Open the URL printed in the console. `/health` returns `ok`. In Development, the seeder fills an empty database with:

- 5 branches, 20 staff, 30 products and stock rows
- 10 shipping zones and 30 rates
- 240 historical transactions over 60 days, with lines, payments and 120 shipments
- money orders, identity checks and stock adjustments

### Demo accounts (password = the `DemoData:Password` secret, e.g. `CounterDemo!2026`)

| Role | Accounts |
|---|---|
| Branch manager | `manager1@apexpost.local` ... `manager5@apexpost.local` (one per branch) |
| Counter clerk | `clerk11@apexpost.local`, `clerk12@apexpost.local`, ... `clerk52@apexpost.local` (two per branch); `clerk-extra1..3@apexpost.local` |
| Auditor | `auditor1@apexpost.local` |
| Administrator | `admin@apexpost.local` |

Things to try:

- **Counter -> New sale.** Stock and the receipt are saved in one transaction.
- **Inventory -> Adjust.** Runs `usp_AdjustStock`.
- **Reports -> Operations reports.** Shows daily sales and low stock (procedures), shipping volume by zone,
  money orders by branch, and branches with no sales.
- **Catalog -> Revise prices** (manager/admin). Runs a set-based `ExecuteUpdate` plus an audit row.
- **JSON API:** `GET /api/reports/daily-sales?branchCode=AP-001&date=2026-11-01` and `/api/reports/low-stock`
  (requires an authenticated manager, auditor or admin).
- Open the same sale/stock item in two tabs and save both. The second save gets **409 Conflict**.

## 4. Tests

```powershell
dotnet test ApexPost.Server.slnf      # all test projects; the MAUI app is left out (it needs the MAUI workload)
```

The tests are split into `ApexPost.UnitTests`, `ApexPost.IntegrationTests` and `ApexPost.Specs`; see the
[Week 5 section](#week-5-testing-strategy) for how to run each one and the latest results.

- Unit and unit-of-work spy tests need no database.
- SQL Server integration and web tests do the following:
  1. Create a throw-away database `ApexPostDb_Test_<guid>`.
  2. Apply the real migrations and run the real seeder.
  3. Drop the database at the end.
- These tests cover round-trips, rollback, concurrency conflicts, procedures, N+1 query count, 409/404/400
  Problem Details, over-posting and authorization.
- By default they use LocalDB. To use another server:
  ```powershell
  $env:APEXPOST_TEST_SQLSERVER = "Server=localhost;Trusted_Connection=True;TrustServerCertificate=True"
  ```

## 5. SQL artefacts (`sql/`)

| File | Content |
|---|---|
| `ApexPostDb_schema.sql` | Idempotent script generated from the migrations |
| `stored-procedures.sql` | The three procedures (same text as the migration) with sample calls |
| `reporting-queries.sql` | Daily sales, low stock, shipping volume, money orders by branch, branches without sales (LEFT JOIN / NOT EXISTS), GROUP BY + HAVING |
| `stock-sale-transaction.sql` | Multi-table T-SQL transaction with TRY/CATCH, `XACT_ABORT`, `THROW` |
| `blocking-demo.sql` | Two-session blocking demo plus observer queries |
| `least-privilege.sql` | `apexpost_app` role: EXECUTE on procedures, DML on tables, DENY DELETE on history |
| `assignment3-compliance.sql` | Catalog queries that list every PK/FK/UNIQUE/CHECK/DEFAULT/rowversion |
| `performance-data.sql`, `performance-workloads.sql` | Volume data (300k transactions) and the measured workloads |
| `performance-evidence/` | `results.json`, actual `.sqlplan` files (open in SSMS), blocking-demo output |

Reproduce the evidence on a full SQL Server instance (it creates and drops `ApexPostDb_Perf`):

```powershell
powershell -ExecutionPolicy Bypass -File scripts/measure-performance.ps1 -Server localhost
powershell -ExecutionPolicy Bypass -File scripts/run-blocking-demo.ps1
```

## Persistence

SQL Server is the only persistence model. The JSON repositories from Weeks 1-2 were removed (ADRs 0002 and 0030
are marked superseded), so every environment, including the tests, runs the same EF Core code.

---

# Week 4: courier offline -> API -> mobile app

## Part A: offline courier store (Couchbase Lite)

| Project | Purpose |
|---|---|
| `ApexPost.Courier.Offline.Domain` | `ShipmentScan` domain record and the ports `IScanRepository` and `IShipmentUploader`. No package references, so the compiler keeps Couchbase out of the domain (ADR 0054) |
| `ApexPost.Courier.Offline` | Couchbase Lite adapter: `CouchbaseScanRepository`, `CourierDatabase` (IDisposable), plus `OutboxService`, `FakeShipmentUploader`, `PendingScanMonitor` |
| `ApexPost.Courier.Offline.Harness` | Console menu: Add Scan, Find by Tracking Number, List Pending, Simulate Sync, Delete Scan, Exit, plus scans per type, an offline toggle, demo seeding and query plans |
| Tests | `ApexPost.IntegrationTests/CourierOffline` (CRUD, SQL++ queries and parameters, indexes, outbox, change listener and clean-up) and `ApexPost.UnitTests/CourierOffline` (architecture rule, outbox logic with Moq) |

```powershell
dotnet run --project ApexPost.Courier.Offline.Harness           # data in %LOCALAPPDATA%\ApexPost\courier-harness
dotnet run --project ApexPost.Courier.Offline.Harness -- --data .\work\courier   # custom folder
dotnet test ApexPost.IntegrationTests --filter "FullyQualifiedName~Courier.Offline"
```

Try it: **9** (seed fictional scans), **2** with `APX-10000001`, **3**, **7** with `courier-007`, **8** (go
offline), **4** (scans stay Pending), **8** again, then **4** (Synced, plus one Failed because of `#reject`).
Every change prints a `[listener]` log line with the changed IDs and the live pending count. The design notes are
in [OFFLINE-DESIGN.md](OFFLINE-DESIGN.md).

## Part B: REST API (`ApexPost.Api`)

ASP.NET Core Web API with minimal hosting (`Program.cs`, no `Startup.cs`). It reuses the Week 3 DbContext,
unit of work and SQL Server composition (`AddApexPostSqlServer`). The additive Week 4 pieces are
`CourierShipmentService`, `EfCourierShipmentRepository` and the `CourierShipments` / `ShipmentScans` tables
(migration `Week4CourierShipmentsApi`).

```powershell
dotnet user-secrets set "ConnectionStrings:ApexPostDb" "Server=(localdb)\MSSQLLocalDB;Database=ApexPostDb;Trusted_Connection=True;TrustServerCertificate=True" --project ApexPost.Api
dotnet run --project ApexPost.Api --launch-profile https      # Development applies migrations on start
dotnet test ApexPost.IntegrationTests --filter "FullyQualifiedName~ApexPost.Api.Tests"   # disposable LocalDB database per run
```

- **Controllers stay thin.** They bind the input, call `CourierShipmentService` and return the HTTP result.
  The status machine, duplicate checks and the delete-only-while-Created rule live in the domain or the service.
- **DTOs only.** The requests are `CreateShipmentRequest`, `UpdateShipmentRequest`, `UpdateStatusRequest` and
  `ScanUploadRequest`; no EF entity is ever bound. Validation uses data annotations plus two custom rules: the
  `[NotInFuture]` attribute and an `IValidatableObject` rule that a Delivered scan needs a signature name.
- **Errors.** `[ApiController]` returns `ValidationProblemDetails` for 400s. `ApiExceptionHandler`
  (`IExceptionHandler`) produces ProblemDetails for 404, 409, 403 and 500, and stack traces appear only in
  Development. `UseStatusCodePages` gives empty-body 404, 405 and 415 responses a ProblemDetails body too.
- **Idempotent scan upload.** `ShipmentScans.Id` *is* the device scan GUID (primary key). Stored IDs and IDs
  repeated within one batch are counted as `duplicatesSkipped`. Scans that would break the status machine are
  listed in `rejected` with a reason.

## Part C: OpenAPI, Swagger UI, versioning and the client SDK

### OpenAPI specification vs the .NET generator vs Swagger UI

| Piece | What it is | In this repo |
|---|---|---|
| **OpenAPI Specification** | A vendor-neutral *standard* (a JSON/YAML format) that describes an HTTP API: paths, operations, parameters, schemas, status codes and security schemes. It is the contract, not a tool. | `contracts/v1.json`, `contracts/v2.json` (OpenAPI 3.0) |
| **Built-in .NET generator** (`Microsoft.AspNetCore.OpenApi`) | Code that *produces* an OpenAPI document from the running app's endpoints. It reads routes, `[ProducesResponseType]`, `[Tags]`, `[EndpointSummary]`, XML comments and the API Explorer groups. `AddOpenApi("v1")` / `AddOpenApi("v2")` register the documents and `MapOpenApi()` serves them at `/openapi/{v}.json`. Transformers customise the result. | `OpenApi/OpenApiConfiguration.cs` (title, description, version, contact; v1 operations marked deprecated) |
| **Swagger UI** (`Swashbuckle.AspNetCore.SwaggerUi`) | A static web page that *reads* an OpenAPI document and renders interactive docs with "Try it out". It generates nothing. Only the UI package is referenced; Swashbuckle's own generator is **not** used, so there is exactly one generator. | `/swagger`, with a dropdown for "v2" and "v1 (deprecated)" |

The OpenAPI documents and Swagger UI are enabled **in Development only**. Hiding documentation is not a security
control: the endpoints are protected by authentication and authorization (Part D), not by being undocumented.

### Rich metadata

- `GenerateDocumentationFile` is on, and every action and DTO has XML comments, which become summaries,
  descriptions and per-response texts.
- Every possible status code has a `[ProducesResponseType]`.
- `[Tags("Shipments")]` / `[Tags("Scans")]` group the operations, and `[EndpointSummary]` gives each one a summary.
- Every action has a stable route name, which becomes its `operationId` and the SDK method name (`CreateShipment`
  becomes `CreateShipmentAsync`). v1 names end in `V1` because route names must be unique.

### Versioning

URL-segment versioning (`/api/v1/...`, `/api/v2/...`) with `ReportApiVersions`. v1 is `Deprecated = true` and has
a Sunset policy. v2 nests the recipient, adds `latestScan` and returns `status` as a string. See
[VERSIONING.md](VERSIONING.md) and [API-NOTES.md](API-NOTES.md).

### Generated client SDK

| Project | Purpose |
|---|---|
| `ApexPost.Client` | NSwag-generated `ApexPostApiClient` / `IApexPostApiClient` from `contracts/v2.json`. The config is `ApexPost.Client/nswag.json`, with the NSwag version pinned in `.config/dotnet-tools.json`. Building the project regenerates `Generated/ApexPostApiClient.g.cs` when the contract changes. Additions live in `ApexPostApiClient.Extensions.cs` (partial class). |
| `ApexPost.Client.Consumer` | Console app. It registers the client with `AddHttpClient`, creates a shipment, fetches it, uploads two scans, and handles a 404 through `ApexPostApiException<ProblemDetails>`. |

```powershell
dotnet tool restore
dotnet build ApexPost.Client                      # runs: dotnet tool run nswag run nswag.json
dotnet run --project ApexPost.Api --launch-profile https
dotnet run --project ApexPost.Client.Consumer -- https://localhost:7301/
powershell -File scripts/update-contracts.ps1     # after an intentional API change
```

`ApexPost.Api/ApexPost.Api.http` has one success and one failure request per endpoint, for both versions.

## Part D: API security and the courier MAUI app

| Project | Purpose |
|---|---|
| `ApexPost.Api` (updated) | JWT bearer (issuer, audience, lifetime and key validated from config), roles (`Courier`/`Admin`), courierId ownership check, partner `X-Api-Key` middleware, HTTPS redirection everywhere plus HSTS outside Development, `Bearer` and `PartnerApiKey` schemes in OpenAPI, Development-only `/dev/token`. |
| `ApexPost.Courier.Core` | Typed `ApexApiClient` (`AddHttpClient<ApexApiClient>()`), `AuthHeaderHandler`, Polly retry / circuit breaker / timeouts with logging, source-generated `CourierJsonContext`, ProblemDetails to friendly messages, `ApiShipmentUploader` (replaces Part A's fake), `SyncCoordinator` (batches of 20 on reconnect). |
| `ApexPost.Courier` | .NET MAUI app (Android emulator + Windows). Screens: Login, New Scan, Pending Scans, Sync Status. Uses SecureStorage for the token, Connectivity for online/offline, and the offline banner. |
| Tests | `ApexPost.UnitTests/CourierClient` (retry, no retry on 4xx, circuit breaker, timeouts, auth handler and 401, JSON tolerance, HTTP status handling) and `ApexPost.IntegrationTests/CourierClient` (end-to-end sync with Couchbase Lite). |

### Setup

```powershell
# API secrets (never committed)
dotnet user-secrets set "Jwt:SigningKey" "$([Convert]::ToBase64String((1..32 | % { [byte](Get-Random -Max 256) })))" --project ApexPost.Api
dotnet user-secrets set "PartnerApi:Keys:demo-partner" "demo-partner-$(New-Guid)" --project ApexPost.Api
dotnet dev-certs https --trust
dotnet run --project ApexPost.Api --launch-profile https

# Tokens (Development): https://localhost:7301/dev/token?roles=Courier&courierId=courier-007   (or roles=Admin)
# Swagger UI: https://localhost:7301/swagger  -> Authorize -> paste the accessToken

# Courier app (needs: dotnet workload install maui)
dotnet build ApexPost.Courier -f net10.0-windows10.0.19041.0 -t:Run       # Windows
dotnet build ApexPost.Courier -f net10.0-android -t:Run                    # running Android emulator

# Everything except the MAUI app (no MAUI workload needed)
dotnet test ApexPost.Server.slnf
```

### Demo script (3-5 minute video)

1. Start the API. In Swagger UI, show 401 (no token), then Authorize with a Courier token and show
   `DELETE` returning 403 and `GET` returning 200. Optionally show `expired=true` giving a 401 "expired" message.
2. Start the app and use **Login**: "Get development token" for `courier-007`.
3. Turn on **airplane mode** in the emulator. Save two **New Scan** entries (create the shipment first as Admin in
   Swagger). The banner says no network, and **Pending** shows 2.
4. Turn airplane mode off. `SyncCoordinator` uploads automatically, **Pending** drops to 0 and **Sync Status**
   shows the time.
5. **Stop the API** and save a scan, then press "Sync now" a few times. The retries are logged, the circuit opens,
   and the banner reads **"Server unavailable Ã¢â‚¬â€œ working offline"**. Start the API again: after 20 s the circuit
   goes half-open, then closed, and the scan syncs.

See [SECURITY.md](SECURITY.md) and [RESILIENCE.md](RESILIENCE.md).

---

# Week 5: testing strategy

The strategy (what we test, at which level and why) is in [TESTING-STRATEGY.md](TESTING-STRATEGY.md). In short:

| Project | Level | What it covers | Needs |
|---|---|---|---|
| `ApexPost.UnitTests` | Unit (~55%) | Domain rules (status machine, weights, value objects), API request validation, services with **Moq** and in-memory fakes, outbox decisions, typed API client with a fake `HttpMessageHandler` (200, 404, 500, timeout, cancellation, ProblemDetails) | Nothing: no database, files or network |
| `ApexPost.IntegrationTests` | Integration (~35%) | EF Core repositories, constraints, stored procedures and migrations on a disposable SQL Server database; MVC app and API end to end with `WebApplicationFactory` and test JWTs; Couchbase Lite repository, listener and device sync | SQL Server LocalDB (installed with Visual Studio) |
| `ApexPost.Specs` | BDD (~10%) | Reqnroll features in business language: `ShipmentCreation.feature` (API level), `ScanSync.feature` (service level) | SQL Server LocalDB |

## Running the tests

```powershell
dotnet test ApexPost.Server.slnf                       # everything (MAUI app excluded)
dotnet test ApexPost.UnitTests                         # seconds, no set-up at all
dotnet test ApexPost.IntegrationTests                  # SQL Server LocalDB + Couchbase Lite
dotnet test ApexPost.Specs                             # Reqnroll scenarios
dotnet test ApexPost.UnitTests --filter "FullyQualifiedName~StaleScanRuleTests"   # the TDD rule only

# Full run with TRX files, a log, and the summary below written into this README (add -Coverage for line coverage)
powershell -ExecutionPolicy Bypass -File scripts/run-tests.ps1
```

All three projects appear in Visual Studio **Test Explorer** (Test > Test Explorer > Run All). Nothing has to be
set up by hand: each SQL Server test fixture creates its own database (`ApexPostDb_Test_<guid>`,
`ApexPostDb_ApiTest_<guid>`, `ApexPostDb_Specs_<guid>`), applies the real migrations and drops it at the end.
Another server can be used with `$env:APEXPOST_TEST_SQLSERVER = "Server=localhost;Trusted_Connection=True;TrustServerCertificate=True"`.
No secrets are needed: the test JWT signing key is random per run.

## Test results

<!-- test-results:start -->
Last run: 2026-11-16 04:15 UTC on DESKTOP-FB55L35, `scripts/run-tests.ps1`. Full log: [docs/test-results/test-output.txt](docs/test-results/test-output.txt).

| Project | Passed | Failed | Skipped | Total | Duration |
|---|---|---|---|---|---|
| ApexPost.UnitTests | 313 | 0 | 0 | 313 | 3 s |
| ApexPost.IntegrationTests | 148 | 0 | 0 | 148 | 30 s |
| ApexPost.Specs | 13 | 0 | 0 | 13 | 3 s |
| **All** | **474** | **0** | **0** | **474** | |
<!-- test-results:end -->

## TDD, BDD and Copilot evidence

- **TDD:** commits `RED:`, `GREEN:` and `REFACTOR:` on `week5-testing`, explained in [TDD-LOG.md](TDD-LOG.md).
- **BDD:** `ApexPost.Specs/Features/*.feature`, with the Background, Scenario Outlines, hooks
  (`Support/Hooks.cs`) and context classes (`Support/ShipmentApiContext.cs`, `Support/CourierSyncContext.cs`).
- **Copilot:** prompts, review decisions and the break-the-code proof in [COPILOT-LOG.md](COPILOT-LOG.md)
  (`scripts/prove-tests-fail.ps1`).

# Week 6: security, quality, observability and the admin panel

| Deliverable | File |
|---|---|
| Logging and telemetry (A5) | [OBSERVABILITY.md](OBSERVABILITY.md) |
| Admin panel (Part B) | [ADMIN-PANEL.md](ADMIN-PANEL.md) |
| SonarQube quality gate (A1) | [QUALITY-REPORT.md](QUALITY-REPORT.md) |
| SAST findings and Burp testing (A2, A3) | [SECURITY-FINDINGS.md](SECURITY-FINDINGS.md) |
| Debugging investigations (A4) | [DEBUGGING-LOG.md](DEBUGGING-LOG.md) |
| Mobile (courier app) security | [MOBILE-SECURITY.md](MOBILE-SECURITY.md) |
| Screenshots | [docs/week6/](docs/week6/) |

Two demo branches are pushed but **never merged**: `week6-vuln-demo` (one labelled SQL injection, hard-coded
secret, insecure storage and XSS example, then the fixes) and `week6-debug-demo` (the memory leak analysed in
DEBUGGING-LOG.md, then the fix).

## Security scans

```powershell
./scripts/security-scan.ps1 -Label main -OutFolder ..\security-scan   # NuGet advisories, .NET security analyzers, gitleaks (Docker)
$s = Read-Host "Sonar token" -AsSecureString
$env:SONAR_TOKEN = [System.Net.NetworkCredential]::new('', $s).Password
./scripts/sonar-analyze.ps1 -Version local                            # SonarQube at http://localhost:9000
```

## Run the admin panel

```powershell
./scripts/set-admin-user.ps1 -UserName admin                     # once: admin user (hash only) in API User Secrets
./scripts/start-telemetry-dashboard.ps1                          # optional: traces and metrics on http://localhost:18888
dotnet run --project ApexPost.Api --launch-profile https          # https://localhost:7301
dotnet run --project ApexPost.Admin --launch-profile https        # https://localhost:7401
```

# MVVM commands lab: ICommand and RelayCommand (courier app)

Two new tabs in the courier MAUI app show button actions done through `ICommand` on a ViewModel, with no
`Clicked` handlers in the page code-behind: **ICommand Lab** (Stage 1, MAUI `Command`) and **RelayCommand Lab**
(Stage 2, a reusable `RelayCommand` with Add, Edit, Delete with confirmation, Clear and Clear all). The offline
banner reuses the same `RelayCommand` for a Dismiss button. Details, decisions and test steps:
[MVVM-COMMANDS.md](MVVM-COMMANDS.md).

```powershell
dotnet build ApexPost.Courier -f net10.0-windows10.0.19041.0 -t:Run     # Windows; the lab tabs work without the API
```

# Weeks 7-8: ApexPost Branch App (.NET MAUI)

`ApexPost.Branch` is the branch staff app for Android and Windows: sign in, dashboard, shipments list (search, status
filters, paging), details with scan history, create / edit / delete, and settings (theme, API address, sign out). It
talks only to the ApexPost API, through the Week 4 typed client. Design, layouts, MVVM, navigation, the endpoint table
and the API limitations: [MAUI-DESIGN.md](MAUI-DESIGN.md). Screenshots: [docs/week7-8/](docs/week7-8/).

## API base addresses

The address is set in one place, `ApexPost.Branch/Config/ApiConfig.cs`:

| Platform | Address | Why |
|---|---|---|
| Windows | `https://localhost:7301/` | the API's `https` launch profile; Windows trusts the ASP.NET Core development certificate |
| Android emulator | `http://10.0.2.2:5302/` | 10.0.2.2 is the PC as seen from the emulator; the emulator does not trust the development certificate, so it uses plain HTTP to a Development-only, http-only API instance (cleartext is allowed for 10.0.2.2 only) |

## Start the API

```powershell
# once: an API user (Admin role), stored as a hash in the API's User Secrets
./scripts/set-admin-user.ps1 -UserName admin

# for Windows: the normal https profile (https://localhost:7301)
dotnet run --project ApexPost.Api --launch-profile https

# for the Android emulator, in a second window: Development, http only, port 5302.
# The API always redirects http to https when it has an https address; with only an http address it has nothing to
# redirect to, so the emulator can use plain http. Development only - never expose the API like this.
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project ApexPost.Api --no-launch-profile --urls http://localhost:5302
```

## Run the app

```powershell
dotnet build ApexPost.Branch -f net10.0-windows10.0.19041.0 -t:Run     # Windows
dotnet build ApexPost.Branch -f net10.0-android -t:Run                    # a running Android emulator
```

Or in Visual Studio: startup project **ApexPost.Branch**, target **Windows Machine** or the emulator, F5.
Sign in with the API user created above. Week 7 ran on sample data: in `App.xaml.cs`, swap the one line to
`new InMemoryShipmentDataService()` (sign in with `demo` / `demo-password`).

# Week 9: Branch Operations Toolkit

Repository: https://github.com/joshishubh03/ApexPost-Project

The Branch App gains seven branch use cases: scan to find (UC1), counter intake with photo and GPS (UC2), dispatch
bag (UC3), QR / Code 128 label (UC4), CSV import (UC5), nearest branch (UC6) and the end-of-day report (UC7). It also
moves to CommunityToolkit.Mvvm, compiled bindings everywhere and URI-based Shell routes. Design:
[WEEK9-DESIGN.md](WEEK9-DESIGN.md). Decisions and measurements: [DECISIONS.md](DECISIONS.md). Screenshots and
evidence: [docs/week9/](docs/week9/). Sample import file: [samples/shipments.csv](samples/shipments.csv).

## Packages

Only these three were added: `CommunityToolkit.Mvvm` 8.4.2, `CommunityToolkit.Maui` 15.0.1 and
`ZXing.Net.Maui.Controls` 0.10.4 (the barcode library, decision D1). `Microsoft.Maui.Controls` stays on the installed
MAUI workload's version (10.0.110); Toolkit 15 needs 10.0.90 or later. The API is unchanged.

## Run on an Android phone (camera and location)

1. On the phone: Settings > About phone > tap "Build number" 7 times; then Developer options > USB debugging on.
2. Connect the phone with USB (or pair it with Wireless debugging) and accept the "Allow USB debugging" prompt.
   `adb devices` must list it as `device`.
3. Start the API's http instance on port 5302 (see "Start the API" above), then forward the port to the phone:

   ```powershell
   adb reverse tcp:5302 tcp:5302      # the phone's 127.0.0.1:5302 now reaches the PC's localhost:5302
   ```

   Run `adb reverse` again after reconnecting the phone. On a real device the app uses `http://127.0.0.1:5302/`; on the
   emulator it keeps using `http://10.0.2.2:5302/` (no `adb reverse` needed there).
4. Build and run:

   ```powershell
   dotnet build ApexPost.Branch -f net10.0-android -t:Run
   ```

5. Copy the sample CSV to the phone for UC5: `adb push samples/shipments.csv /sdcard/Download/`.

The camera permission is asked for when the scanner opens or the first photo is taken, and location when "Mark
received here" or the branch finder is used. If a permission is refused, the screen explains it and offers
**Open settings**. The emulator can run every screen (its camera is simulated; set a location under Extended controls
> Location).

## What works on Windows

| Feature | Windows |
|---|---|
| UC1 / UC3 scanner | no camera view; the tracking number is typed (manual entry) |
| UC2 photo | "Take photo" opens the Windows camera; on a PC without a webcam (my lab VM: "We can't find your camera") the separate **Choose photo file** button picks an image file instead |
| UC2 / UC6 location | Windows location if it is turned on (on my lab VM it is a coarse network position, about ±8 km); otherwise a message, the intake is saved without a location. The branch finder can always sort from a chosen city |
| UC4 label, UC5 CSV import, UC7 report | the same as on Android (Windows file dialogs) |
| Vibration | not available; the colour flash is shown |

## Phone build used for the screenshots and measurements

The emulator screenshots use the live API. My API runs on the lab VM, which my phone cannot reach, so for the phone
screenshots and the D1–D3 measurements I installed a build with the app's built-in sample data (the same
`InMemoryShipmentDataService` as the Weeks 7–8 sample mode; sign in with `demo` / `demo-password`):

```powershell
dotnet build ApexPost.Branch -f net10.0-android -c Debug -p:BranchSampleData=true -p:EmbedAssembliesIntoApk=true
```

The Windows app can be started the same way (`-f net10.0-windows10.0.19041.0 -p:BranchSampleData=true`) so that a
label generated on the laptop (UC4) has the same tracking numbers as the phone. Without `BranchSampleData` both builds
use the live API as described above.

Personal evidence: as agreed with my trainer, the personal code is one I chose (`APEXPOST-W9-JOSHI-28122026`), and
normal intake screenshots replace the handwritten parcel label, and screenshots replace the screen recording.

Handwritten D1–D8 summary: not included. `docs/week9/decisions-summary-ai-generated.png` is an AI-generated
image of my one-line summary of D1–D8, not a handwritten page photographed through the app.

## Settings that back the decisions

Bag limit (D7), GPS accuracy, timeout and last-known fallback (D3), photo size, JPEG quality and how long photos are
kept (D2), CSV row limit and continue / stop on errors (D5). The **Measurements** list in Settings records each
decode time, GPS fix and photo size on the device, and can be exported as CSV.

## AI usage note (Week 9)

I used Claude (Anthropic) as an assistant for the code of this assignment: to help draft the C# and XAML, the
PowerShell build scripts, WEEK9-DESIGN.md and this README section, and to explain build errors and fix bugs found
while testing. With my permission it also operated the Android emulator and the Windows app on my lab VM to capture
the emulator and Windows screenshots. I reviewed every file before adding it, ran the use cases on my own phone and on
Windows, and took the phone screenshots and the measurements myself. The measurements and choices in DECISIONS.md
are mine; the wording of its explanations was drafted with an AI tool and arranged with Claude, and DECISIONS.md says
so at the top.

# Week 10: Offline counter, push alerts and legacy migration

Repository: https://github.com/joshishubh03/ApexPost-Project (branch `week10-offline-push-migration`, not merged
into `main` yet; the Upgrade Assistant run is on branch `week10-ua-automated`).

| Document | What |
|---|---|
| [WEEK10-DESIGN.md](WEEK10-DESIGN.md) | Outbox → SQL Server diagram, Firebase → phone → Notifications page diagram, OWASP M1/M9/M10 table, service lifetimes |
| [MIGRATION-ASSESSMENT.md](MIGRATION-ASSESSMENT.md) | ApexPost Courier: inventory, dependency audit, breaking changes, mapping, Upgrade Assistant vs manual, greps |
| [DECISIONS-W10.md](DECISIONS-W10.md) | D1–D8 with my own measurements |
| [docs/week10/](docs/week10/) | Screenshots, `upgrade-assistant-log.txt`, `build-automated.txt`, `build-final.txt` |
| [legacy/apexpost-courier-legacy/](legacy/apexpost-courier-legacy/) | The trainer's Xamarin.Forms app, unchanged |
| [courier-maui/](courier-maui/) | The migrated .NET 10 MAUI single-project Courier app |

## Packages (Branch app)

- `Couchbase.Lite` 4.1.3, and on Android `Couchbase.Lite.Support.Android` 4.1.3.
- Android only: `Plugin.Firebase.Core` 4.2.0 and `Plugin.Firebase.CloudMessaging` 4.0.1. The Firebase packages are referenced for the Android target only, because the plugin has no Windows support.
- The API has no Firebase package or key: all push messages are sent by hand from the Firebase Console.

## Add your own google-services.json (Firebase)

`google-services.json` is a secret and is never committed (`.gitignore` has `**/google-services.json`).
`ApexPost.Branch/Platforms/Android/google-services.sample.json` shows its shape with placeholder values.

1. In the [Firebase Console](https://console.firebase.google.com) create a project (or use yours), then
   **Add app → Android** with the package name **`com.apexpost.branch`** (the app's `ApplicationId`).
2. Download `google-services.json` and copy it to `ApexPost.Branch/Platforms/Android/google-services.json`.
   The project file includes it as `GoogleServicesJson` only when the file exists, so a clone without it still
   builds (the app then runs without push, and Settings shows "No token").
3. Build and run on the phone (below). In the app: **Settings → Alerts** on (Android asks for notification
   permission), then **Copy token**.
4. Firebase Console → **Messaging → New campaign → Notifications → Send test message** → paste the token. To open a
   shipment when the notification is tapped, add **Additional options → Custom data**: key `trackingNumber`, value
   e.g. `APX-10000301`. Messages can also go to the topic `branch-<branch code>` (default `branch-PNQ-01`).
   When Android shows the message itself (app in the background or closed), it passes only the custom data to the app,
   not the title and text. To see them in the app's list too, add custom data keys `title` and `body` with the same text.

## Database migration (Intakes and IdempotencyKeys)

The migration `20270101165209_Week10IntakesAndIdempotency` adds the tables `dbo.Intakes` (counter intakes from
`POST /api/intakes`) and `dbo.IdempotencyKeys` (processed `Idempotency-Key` values and their first answer):

```powershell
dotnet tool restore
sqllocaldb start MSSQLLocalDB
dotnet ef database update --project ApexPost.Infrastructure --startup-project ApexPost.Web
```

The same change as a script: `sql/week10-intakes-idempotency.sql`. The full idempotent script
`sql/ApexPostDb_schema.sql` was regenerated. To check that a replay created no second row:

```sql
SELECT TOP (20) [Key], Method, Path, StatusCode, DeviceId, CreatedAtUtc FROM dbo.IdempotencyKeys ORDER BY CreatedAtUtc DESC;
SELECT TOP (20) Id, TrackingNumber, Condition, IdempotencyKey, DeviceId, CapturedAtUtc FROM dbo.Intakes ORDER BY ReceivedAtUtc DESC;
```

## New endpoints and headers

- `POST /api/intakes` and `GET /api/intakes/{id}` (version-neutral, bearer token).
- `Idempotency-Key` on POST/PUT/PATCH: a repeat gets the first answer again with `Idempotent-Replayed: true`.
- `If-Match` on `PUT`/`PATCH /api/v2/shipments/...`: a different version gives `409` with the server's shipment in `current`.
- `ShipmentResponseV2.version`.

Every new request, success and failure, is in [ApexPost.Api/ApexPost.Api.http](ApexPost.Api/ApexPost.Api.http)
(section "Week 10"). Change log: [VERSIONING.md](VERSIONING.md).

## Run the Branch app on the phone against the live API

The phone reaches the API on the PC it is plugged into, through USB and `adb reverse` (see "Run on an Android phone" in Week 9):

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project ApexPost.Api --no-launch-profile --urls http://localhost:5302
adb reverse tcp:5302 tcp:5302
dotnet build ApexPost.Branch -f net10.0-android -t:Run
```

Status changes need a user with the **Courier** role (the v2 status endpoint is Courier-only), and creating a shipment
needs **Admin**. This gives one user both:

```powershell
./scripts/set-admin-user.ps1 -UserName admin -CourierId courier-007
```

The phone must also have Wi-Fi or mobile data on: the app counts as online only when Android reports internet access.

Tests of the app's outbox and offline logic (no phone needed): `dotnet test ApexPost.Branch.Tests`.

## Offline behaviour in short

- **Saved locally first.** Creating a shipment, changing a status and saving a counter intake are saved in Couchbase Lite first, then queued in the outbox.
- **Outbox count.** The Shipments page shows **Waiting to send (n)**, which opens the **Sync** page. Entries survive closing the app.
- **When sending starts:** when the connection comes back, when the app starts or resumes, after signing in, from **Send now**, after each new entry, and after the growing wait that follows a failed try.
- **Shipments list.** It reads the cache first and shows "Last updated"; in airplane mode it shows the cached data, also after a restart. The saved sign-in is resumed from SecureStorage without the network.
- **Alerts page.** The bottom bar has **Alerts (n)** (unread count), which opens the Notifications page.
- **Windows.** Settings says Firebase is Android only; offline storage and in-app notifications work the same.

## Migration of ApexPost Courier

```powershell
dotnet build courier-maui\ApexPost.Courier\ApexPost.Courier.csproj -f net10.0-android     # 0 errors, no Xamarin packages
dotnet build courier-maui\ApexPost.Courier\ApexPost.Courier.csproj -f net10.0-android -t:Run
```

## AI usage note (Week 10)

The assignment brief asks for a signed statement that no AI tools were used. **I can't sign that statement, because
it would not be true.** My trainer told our group (in front of our manager) that the restriction was added by
mistake and that AI tools may be used this week. Written confirmation from the trainer: pending.

What the AI assistant did:
- helped write the code (API changes, Branch app, migrated Courier app);
- helped write the design and migration documents and this README section;
- helped fix build errors;
- with my permission, ran the build and Git commands on my lab VM;
- reviewed the finished code on 2 January 2027, fixed the defects it found and added the tests in
  `ApexPost.Branch.Tests` and `IdempotencyStoreTests` (those commits say "AI-assisted").

What I did myself:
- created the Firebase project and kept my `google-services.json` out of Git;
- reviewed the changes.

Still to be done by me, and not in the repository yet:
- run and test the app on my own phone;
- take the screenshots and the recording;
- take the measurements and write DECISIONS-W10.md.
