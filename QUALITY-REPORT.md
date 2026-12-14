# Quality report (Week 6 A1)

SonarQube Community Edition runs locally in Docker (`http://localhost:9000`, project key `ApexPost_Project1`) and
analyses the whole server solution (`ApexPost.Server.slnf`: Domain, Application, Infrastructure, Observability, Web,
Api, Admin, Client, Courier.Core, Courier.Offline and the three test projects). The MAUI app is outside the filter
(it needs the MAUI workload); its shared code (Courier.Core, Courier.Offline) is analysed.

## 1. How the analysis runs

```powershell
$env:SONAR_TOKEN = "<token>"                       # this window only, never in a file
./scripts/sonar-quality-gate.ps1                   # once: creates and assigns "ApexPost Gate"
./scripts/sonar-analyze.ps1 -Version week6-baseline
./scripts/sonar-export.ps1 -Label baseline         # numbers and issues as JSON for this report
```

| Step | Detail |
|---|---|
| Scanner | `dotnet-sonarscanner` 12.1.0, pinned in `.config/dotnet-tools.json` |
| Coverage | coverlet (`coverlet.collector` 6.0.4, already in the three Week 5 test projects) in **OpenCover** format: `dotnet test --collect "XPlat Code Coverage" -- ...Format=opencover`, imported with `sonar.cs.opencover.reportsPaths=**/TestResults/**/coverage.opencover.xml` |
| Excluded from analysis | NSwag-generated client (`**/Generated/**`), EF migrations, `wwwroot/lib` (third-party JS/CSS), Reqnroll generated `*.feature.cs`, docs, SQL scripts |
| Excluded from coverage only | the test projects themselves, the console demo apps (Harness, Client.Consumer) and `Program.cs` composition roots |
| New code | "Previous version": each run gets `-Version`, so after the baseline everything changed by the fixes is new code |

## 2. Baseline and result

Baseline: SonarQube 26.11.0.134175, analysis `week6-baseline` on branch `week6-security-admin` (before any fix).
Numbers from `sonar-baseline-measures.json`; screenshot `docs/week6/a1-sonar-baseline.png`. The "after" column is
from the final `week6-after` analysis (commit `8f1d93b`, `sonar-after-*.json`; screenshot
`docs/week6/a1-sonar-after.png`).

| Measure | Baseline | After fixes |
|---|---|---|
| Quality gate | **Failed** (new-code coverage 26.3 % < 70 %, 5 new issues > 0) | **Passed** (all 8 conditions) |
| Bugs (reliability issues) | 4 (2 High: S8949, 2 Medium: S3903) | **0** |
| Reliability rating | C | **A** |
| Vulnerabilities (security issues) | 0 (security rating A) | **0** (security rating A); the 2 S7039 found on the way were fixed |
| Security hotspots (to review) | 0 | 0 |
| Code smells (maintainability issues) | 62 (maintainability rating A) | **47** (rating A) |
| High / Blocker issues | 2 / 0 | **0 / 0** |
| Coverage (line coverage) | 70.6 % (74.7 %) | **71.8 % (75.6 %)** |
| Duplications | 0.7 % | 0.7 % |
| Technical debt / debt ratio | 40 min / 0.0 % | **30 min** / 0.0 % |
| Lines of code | 14,953 | 14,998 |

Open issues: **66 → 47**. Where the 66 baseline issues came from:

| Source | Count | Rules |
|---|---|---|
| SonarQube C# rules (`csharpsquid`) | 12 | S6964 ×8, S8949 ×2, S3903 ×2 |
| .NET analyzers imported by the scanner (`external_roslyn`, severity Info) | 54 | CA1873 ×18, CA1859 ×7, ASP0015 ×6, CA1861 ×4, CA1068 ×4, CA1512 ×3, SYSLIB1045, CA1822, CA1869, CS9236 ×2 each, CA1828, CA1865, ASP0025, ASP0027 |

Why the baseline gate failed: every condition looks at **new code**, and at the baseline the new-code window was
the Week 6 work done since the first trial analysis. Its five new issues were in Week 6 files (ASP0015 ×3 in the
admin security-headers middleware, CA1873 in the sign-in endpoint, CA1861 in a test); all five are fixed below.
The coverage figure for that window is explained in section 4.

## 3. Quality gate: "ApexPost Gate"

Created by `scripts/sonar-quality-gate.ps1` and assigned to the project (screenshot `docs/week6/a1-quality-gate.png`).
All conditions apply to **new code**, so the gate stops things getting worse without failing on old code that was
written before the gate existed. The exported definition is in `sonar-baseline-gate.json`.

| Condition (new code) | Threshold | Why |
|---|---|---|
| Coverage | ≥ 70 % | Matches the Week 5 risk-based strategy: new code arrives with tests; 70 % leaves room for composition code that is covered by integration tests rather than unit tests |
| Issues | 0 | Nothing new is merged with an open finding: it is fixed, or reviewed and marked Accepted with a reason |
| Blocker / High issues | 0 | A new bug or vulnerability of that severity must be fixed, never merged |
| Security hotspots reviewed | 100 % | Every hotspot gets a human decision (safe / fixed) before merge |
| Reliability, security, maintainability rating | A | Same bar as the issue counts, expressed as ratings |
| Duplicated lines | ≤ 3 % | Catches copy-paste between the API, Web and Admin hosts |

## 4. Fixes

Every fix is in one commit ("Week 6 A1: fix SonarQube findings and refactor counter validation"); unit,
integration and BDD suites stay green.

| # | Rule | Where | Kind | Fix | Test |
|---|---|---|---|---|---|
| 1 | S8949 (High) ×2 | `Web/Middleware/MaintenanceModeMiddleware.cs`, `PartnerApiKeyMiddleware.cs` | Bug | `WriteAsJsonAsync(..., context.RequestAborted)`: a client that disconnects no longer leaves the write running | `Maintenance_mode_keeps_health_available_and_returns_503_elsewhere` (the partner branch only runs when no key is configured) |
| 2 | S3903 ×2 | `Client.Consumer/Program.cs` | Bug | `BearerTokenHandler` and `DevToken` moved out of the global namespace into `ApexPost.Client.Consumer` (own files) | console demo builds and runs |
| 3 | S6964 ×2 | `Web/Models/RefundMoneyOrderInputModel.cs`, `ReverseCounterTransactionInputModel.cs` | Code smell (real under-posting) | Ids are now `Guid?` with `[Required]`. Before, `[Required]` on a `Guid` could never fail, so a form without the id bound `Guid.Empty` and reached the service | `UnderPostingTests` (failed before, pass now); `SqlServerWebTests.A_manager_post_without_the_record_id_is_rejected_by_model_validation`: a manager's post without the id now gets 400 ValidationProblemDetails naming the field (from the global `ModelValidationActionFilter`) instead of a redirect from the service |
| 4 | ASP0015 ×6 | Admin and Web security-headers middleware | Code smell | Typed `IHeaderDictionary` properties (`ContentSecurityPolicy`, `XContentTypeOptions`, `XFrameOptions`) instead of string keys: no typo can silently drop a header | `Security_headers_are_added_to_mvc_responses` |
| 5 | CA1512 ×3 | `Money.Multiply`, `HttpCourierTrackingClient`, `SimulatedCourierTrackingClient` | Code smell | `ArgumentOutOfRangeException.ThrowIfNegative` / `ThrowIfLessThan` | `ValueObjectTests`, `HttpCourierTrackingClientTests`, `CourierTrackingClientTests` |
| 6 | CA1865 | `HttpCourierTrackingClient.EnsureTrailingSlash` | Code smell | `EndsWith('/')` | `HttpCourierTrackingClientTests` |
| 7 | CA1873 ×2 | `Api/Security/AuthEndpoints.cs`, `Api/ErrorHandling/ApiExceptionHandler.cs` | Code smell | Information logs guarded by `logger.IsEnabled(LogLevel.Information)` | `AuthApiTests`, `ScansApiTests` (404 problem details) |
| 8 | CA1861 | `UnitTests/Admin/ApiProblemTests.cs` | Code smell | `Assert.Single` instead of a new array on every call | itself |
| 9 | **Cognitive complexity (S3776)** | `Web/Models/CreateCounterTransactionInputModel.Validate` | Refactor | See below | `CreateCounterTransactionInputModelTests` (11 cases) |
| 10 | S7039 ×2 (found by the first after-run) | Admin and Web security-headers middleware | Vulnerability | See "A finding uncovered by a fix" below | `Security_headers_are_added_to_mvc_responses` + manual check (no CSP errors in the browser console) |

### The cognitive-complexity refactor

`CreateCounterTransactionInputModel.Validate` was one 85-line iterator that checked the money order, the shipping
service, the parcel and the dimensions in a single flat list of 14 `if` statements mixing `&&` and `||`, plus a
`foreach` with a nested `if`. SonarQube measured the file at **35** cognitive complexity, almost all of it in that
one method, so the method was more than twice the S3776 limit of 15. (S3776 itself raised no issue: the server
applies the "Sonar way core" profile to C#; `sonar-baseline-rule-s3776.json` shows where the rule is active. The
method was chosen from the per-file measure instead, which is the same number the rule uses.)

It is now four rule groups joined with `Concat`: quantities, money order, shipping service (split into "a service
is selected" and "no service is selected", which removed the repeated `ShippingRateId is not null &&` from every
condition) and parcel dimensions, with small named predicates such as `HasAnyParcelDimension()` and
`IsPositiveWithTwoDecimals()`. The file now measures **30** spread over 15 small methods, and the largest one
(`ValidateSelectedShippingService`) scores 10 by Sonar's counting rules, under the limit. Messages, member names and
the order of results are unchanged; the 11 characterisation tests in `CreateCounterTransactionInputModelTests` pin
that.

| `CreateCounterTransactionInputModel.cs` | Baseline | After |
|---|---|---|
| Cognitive complexity (file, SonarQube) | 35 | 30 |
| Largest single method | `Validate` ≈ 35 | 10 |
| Cyclomatic complexity (file, SonarQube) | 78 | 84 (more, smaller methods) |

Per-file values are in `sonar-*-complexity.json` (screenshot `docs/week6/a1-cognitive-complexity.png`).

### A finding uncovered by a fix (S7039)

The first `week6-after` run brought two **new** issues, both S7039 "Content Security Policies should be
restrictive", and the gate failed on them (new issues 2, security rating C on new code). They are a direct result
of fix 4: once the headers were written through the typed `ContentSecurityPolicy` property, SonarQube could read
the policy and saw `style-src 'unsafe-inline'` in both apps (and `connect-src ws: wss:` in the admin panel, which
allows a WebSocket to any host). The weakness was there before; the string-keyed header simply hid it.

Fixed rather than accepted:

- **Web**: the only two inline styles (a `style=` attribute in `EditStaff.cshtml` and a print `<style>` block in
  `Shipping/Label.cshtml`) moved to `wwwroot/css/site.css`; the CSP is now `style-src 'self'` and also gained
  `form-action 'self'`.
- **Admin**: Blazor's built-in reconnect dialog injects its own styles, so the app now has its own reconnect panel
  (`#components-reconnect-modal` in `App.razor`, styled in `app.css`); Blazor only toggles CSS classes on it. The CSP
  is now `style-src 'self'` and `connect-src 'self'` (CSP Level 3 'self' covers the same-host WebSocket).

The quality gate did its job here: a change that looked cosmetic exposed a real security setting. The final
run reports both S7039 issues as Fixed and 0 vulnerabilities.

### Final gate (new code since `week6-baseline`)

| Condition | Threshold | Result |
|---|---|---|
| Coverage | ≥ 70 % | 87.2 % ✔ |
| Duplicated lines | ≤ 3 % | 0.0 % ✔ |
| Issues | 0 | 0 ✔ |
| Blocker / High issues | 0 | 0 / 0 ✔ |
| Reliability / security / maintainability rating | A | A / A / A ✔ |

### New-code coverage

The after run's new-code window ("previous version" = `week6-baseline`) holds only the lines changed by these
fixes: **87.2 %** covered, against the 70 % condition.

### Critical / Blocker issues

There were no Blocker issues. The only High issues were the two S8949 findings, both fixed (fix 1). No High or
Blocker issue was accepted.

### Remaining issues (reviewed, not fixed)

Nothing is suppressed in code (no `#pragma` or `[SuppressMessage]`) and no rule was switched off. The six remaining
S6964 issues are marked **Accepted** in SonarQube with the reason below (they stay visible in the Accepted filter).
The Info-level .NET analyzer suggestions stay open as a visible backlog:

| Rule | Where | Reason |
|---|---|---|
| S6964 | `LoginInputModel.RememberMe`, `ReverseCounterTransactionInputModel.IsRefund`, `OperationsReportQuery.Threshold` | `false` / `10` is the intended value when the field is absent: an unticked checkbox posts nothing, the Void button posts `IsRefund=false`, and the report threshold has an initialiser and a `[Range]` |
| S6964 | `UpdateStaffInputModel.Id` | The model's own `Validate` already rejects `Guid.Empty` ("Select a staff account to update.") |
| S6964 | `CreateTerminalInputModel.BranchId`, `StockAdjustmentInputModel.ProductId` | An empty id is rejected by the service ("Select an existing branch for this terminal." / "Select an active catalogue product."). Same `Guid?` change as fix 3 is planned |
| CA1873 ×16 | Courier.Core, Courier.Offline, Client.Consumer, older Api code | These Information/Warning logs are enabled in every environment, so a guard would never skip the call. Moving to `[LoggerMessage]` source-generated logging is the planned clean-up |
| CA1068 ×4 | `MoneyOrderService` | Changing the parameter order of a public service method touches every caller and test; planned with the next API change |
| CA1859, CA1861, CA1869, SYSLIB1045, CA1822, CA1828, CS9236, ASP0025, ASP0027 | mostly tests and composition code | Info-level performance or style suggestions with no behaviour impact; kept on the backlog |

## 5. Screenshots (`docs/week6/`)

| File | Shows |
|---|---|
| `a1-sonar-baseline.png` | Activity tab, custom graph of Bugs, Vulnerabilities and Code Smells: the `week6-baseline` point (4 / 0 / 62) next to the `week6-after` point (0 / 0 / 47) |
| `a1-quality-gate.png` | Quality Gates → "ApexPost Gate": the eight conditions |
| `a1-issues-fixed.png` | Issues tab filtered on status Fixed: the issues closed by the fixes in section 4 |
| `a1-cognitive-complexity.png` | Measures → Complexity → Cognitive Complexity, `ApexPost.Web/Models`: `CreateCounterTransactionInputModel.cs` at 30 |
| `a1-sonar-after.png` | Overview after `week6-after`: quality gate Passed |
