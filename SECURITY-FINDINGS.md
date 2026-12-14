# Security findings (Week 6 A2 and A3)

Scope: `ApexPost.Api`, `ApexPost.Web`, Application / Domain / Infrastructure, the courier client
(`ApexPost.Courier.Core`, `ApexPost.Courier.Offline`, the MAUI app) and the new `ApexPost.Admin`. Everything was
tested on localhost only, with fictional data. Mobile-specific controls are in [MOBILE-SECURITY.md](MOBILE-SECURITY.md).

## 1. Tools

| # | Tool | How it was run | What it covers |
|---|---|---|---|
| T1 | **SonarQube** Community Build 26.11 (security rules and hotspots, "Sonar way core") | `scripts/sonar-analyze.ps1` | C# vulnerabilities, security hotspots (SQL formatting, hard-coded credentials, temp folders, CSP), secrets in text files |
| T2 | **NuGet advisories**: `dotnet list package --vulnerable --include-transitive`, plus NuGet audit in every restore (NU1902/NU1903 are build errors) | `scripts/security-scan.ps1` | Known CVEs/GHSAs in direct and transitive packages |
| T3 | **.NET analyzers** with every security rule enabled (`-p:AnalysisModeSecurity=All`) | `scripts/security-scan.ps1` | CA2100 (SQL), CA3001–CA3012 (injection), CA5xxx (crypto, certificates, deserialization) |
| T4 | **gitleaks** (Docker image `zricethezav/gitleaks`) over the working tree and the history of every branch | `scripts/security-scan.ps1` | Secrets in files and Git history (values redacted in the report) |
| T5 | **Burp Suite Community** (proxy, Repeater, Decoder) | Section 6 | Dynamic tests of the running API, Web app and admin panel |

Scan outputs are saved outside the repository (`a2-<label>-*.txt/json`), because a secrets report must not be
committed. Every fix below also has an automated regression test (section 5), so a regression fails the build
instead of waiting for the next scan.

### Scan results on `week6-security-admin`

| Tool | Result |
|---|---|
| T1 SonarQube | After A1: 0 vulnerabilities, 0 security hotspots, security rating A (QUALITY-REPORT.md). Two S7039 CSP issues surfaced during A1 and were fixed (F-03) |
| T2 NuGet advisories | Two vulnerable packages found by NuGet audit during Week 6 and fixed (F-01, F-02). Final scan (13 Dec 2026): **no vulnerable packages** in any of the 16 server projects |
| T3 .NET security analyzers | 27 warnings in 4 rules: CA5391 ×20 and CA5395 ×3 (F-15), CA2100 ×4 and CA5394 ×2 (F-16). No CA3xxx injection or CA53xx crypto/certificate warning |
| T4 gitleaks | 106 commits scanned (all branches), **23 findings, none a live secret**: 20 PBKDF2 password hashes of fictional demo staff in a since-deleted seed file (F-14), 2 README placeholders and 1 sample token in a test (F-12). The reviewed fingerprints are listed in `.gitleaksignore`, so a re-scan reports only new findings |

## 2. Findings

Severity follows the tool's rating where there is one, otherwise CVSS-style judgement (High / Medium / Low / Info).

| ID | Tool | Category | File and line | Severity | Status | Fix commit | Reasoning |
|---|---|---|---|---|---|---|---|
| F-01 | T2 (NU1903) | Vulnerable dependency | `ApexPost.Api/ApexPost.Api.csproj` (transitive `Microsoft.Bcl.Cryptography` 10.0.2) | High | **Fixed** | `f0d7ec1` "pin Microsoft.Bcl.Cryptography 10.0.16" | GHSA-jhxf-6qff-p2jg / CVE-2026-128145 affects 10.0.0–10.0.15. Pinned the first patched version as a direct reference |
| F-02 | T2 (NU1902) | Vulnerable dependency | `ApexPost.Observability/ApexPost.Observability.csproj` (`OpenTelemetry.Exporter.OpenTelemetryProtocol` 1.14.0) | Medium | **Fixed** | `a33fdc3` (A5, OpenTelemetry 1.15.3) | GHSA-g94r-2vxg-569j, GHSA-4625-4j76-fww9, GHSA-mr8r-92fq-pj8p, GHSA-q834-8qmm-v933. Upgraded the OpenTelemetry packages together to 1.15.3 |
| F-03 | T1 (S7039 ×2) | XSS (defence in depth) | `ApexPost.Web/Middleware/SecurityHeadersMiddleware.cs:14`, `ApexPost.Admin/Services/AdminSecurityHeadersMiddleware.cs:18` | Medium | **Fixed** | `8f1d93b` "tighten Content Security Policy (S7039)" | `style-src 'unsafe-inline'` in both apps and `connect-src ws: wss:` (any host) in the admin panel. Inline styles moved to CSS; the admin panel got its own reconnect panel; CSP is now `style-src 'self'` and `connect-src 'self'` |
| F-04 | T1 (S6964 ×2) | Input validation (under-posting) | `ApexPost.Web/Models/RefundMoneyOrderInputModel.cs:9`, `ReverseCounterTransactionInputModel.cs:9` | Medium | **Fixed** | `ae0dda9` "fix SonarQube findings" | `[Required]` on a non-nullable `Guid` can never fail, so a form without the id reached the service with `Guid.Empty`. Ids are now `Guid?` |
| F-05 | Manual review + T3 | SQL injection | `ApexPost.Infrastructure/Persistence/StoredProcedures/SqlServerStoredProcedureService.cs:27, 47, 72-73` | Info | **False positive / safe** | none | The three stored-procedure calls use `Database.SqlQuery<T>($"EXEC ... @BranchCode = {branchCode} ...")`. The argument is a `FormattableString`, so EF Core turns every `{value}` into a `DbParameter`; no text is concatenated. All other data access is LINQ (parameterised by EF Core) |
| F-06 | Manual review | SQL injection | `ApexPost.Infrastructure/Persistence/IdempotentScriptMigrationsSqlGenerator.cs:68` | Info | **False positive / safe** | none | Builds `EXEC(N'...')` from migration SQL at design time (developer-written text, quotes doubled), never from user input. Stored procedures contain no dynamic SQL (`sp_executesql`/`EXEC(@sql)` not used) |
| F-07 | Manual review + T1 | XSS | all `*.cshtml`, `*.razor`; API error handling | Info | **No instance** | none | No `Html.Raw`, `MarkupString` or `HtmlString` anywhere; Razor and Blazor HTML-encode by default. API errors are `application/problem+json`, never HTML. Guarded by `SecurityConfigurationTests.Views_and_components_never_render_raw_html` |
| F-08 | Manual review | Insecure storage (token) | `ApexPost.Courier/Services/PlatformServices.cs:11-22` | Info | **No instance** | none | The courier's JWT is stored only in MAUI `SecureStorage` (Android Keystore / Windows DPAPI), never in Preferences or files. Guarded by `TokenStorageTests` |
| F-09 | Manual review | Insecure storage (personal data in a local database) | `ApexPost.Courier.Offline.Domain/Domain/ShipmentScan.cs` (`SignatureName`), stored by `CourierDatabase` (Couchbase Lite) | Medium | **Accepted risk** | none | A Delivered scan keeps the recipient's signature name in the offline database until it is synced. Couchbase Lite Community has no database encryption. Mitigations: app-private storage, `android:allowBackup="false"`, device encryption, no other personal data stored offline. See MOBILE-SECURITY.md |
| F-10 | Manual review + A5 tests | Insecure storage (logs) | `ApexPost.Observability/SensitiveDataMaskingEnricher.cs` | Info | **No instance** | `a33fdc3` | Passwords, tokens, API keys, cookies, phone, e-mail, recipient name and address are masked before any sink, and bearer tokens/JWTs inside messages are redacted. Proved by `SensitiveDataMaskingTests` |
| F-11 | T4 + T1 + manual | Hard-coded secrets | `appsettings*.json`, all source, Git history | Info | **No instance** | none | JWT signing keys, partner API keys and admin password hashes live in User Secrets; connection strings use Windows authentication (no password). gitleaks found no live secret in the working tree or history (see F-12, F-14) |
| F-12 | T4 + manual review | Hard-coded secrets (false positives) | `ApexPost.UnitTests/Observability/SensitiveDataMaskingTests.cs:14` (gitleaks `jwt`), `README.md:80,83` in commits `01632fc`/`9781b4c` (`curl-auth-header`), `ApexPost.IntegrationTests/Api/ApiTestHost.cs:82`, `SqlServer/SqlServerTestDatabase.cs:20` | Info | **False positive** | none | A sample token whose "signature" is the text `signature-value`, used to prove log masking; the README value is the placeholder `replace-with-a-local-secret`; the test passwords are fictional and only valid for disposable test hosts and databases. Fingerprints recorded in `.gitleaksignore` |
| F-15 | T3 (CA5391 ×20, CA5395 ×3) | CSRF / HTTP verbs | `ApexPost.Web/Controllers/*Controller.cs` (every `[HttpPost]` action); `HomeController.cs:19, 54, 61` | Low | CA5391: **False positive**. CA5395: **Fixed** | "Week 6 A2: GET-only read pages" | CA5391 cannot see the global `AutoValidateAntiforgeryTokenAttribute` filter added in `Program.cs`, so it reports every POST action; the filter does apply (a POST without a token gets 400, B-10 and the new test). CA5395: `Index`, `Privacy` and `Error` accepted any HTTP method; they are now `[HttpGet]` |
| F-16 | T3 (CA2100 ×4, CA5394 ×2) | SQL injection / weak randomness | `ApexPost.IntegrationTests/SqlServer/SqlScripts.cs:53, 78`, `SqlScriptTests.cs:191`, `SqlConstraintTests.cs:213`; `ApexPost.Client.Consumer/Program.cs:42`, `ApexPost.IntegrationTests/Api/ApiTestHost.cs:19` | Info | **False positive** | none | CA2100: test helpers that run the repository's own `.sql` scripts and fixed statements against a disposable test database; no user input. CA5394: `Random` only makes demo tracking numbers and test ids, never a secret, token, salt or key (password hashing uses ASP.NET Core's `PasswordHasher`, which uses a cryptographic RNG) |
| F-14 | T4 (`generic-api-key` ×20) | Hard-coded secrets (password hashes in history) | `data/staff.json` (added in `11cb5f7`, deleted in `5eca7d3`) | Low | **Accepted risk** | none | The Week 1 file-based staff store committed ASP.NET Core Identity v3 hashes (PBKDF2-HMAC-SHA512, 100,000 iterations, salted) of 20 fictional demo accounts. The file no longer exists and the accounts are now seeded into SQL Server from the `DemoData:Password` User Secret. Hashes cannot be reversed directly, but anyone with the history could try offline guessing, so the demo password must never be reused for a real account. History is not rewritten because the accounts are fictional and the repository history is part of the assessment |
| F-13 | Process review | Secret exposure outside the repository | SonarQube analysis token | Medium | **Fixed (rotated)** | none (not in Git) | Analysis tokens were twice copied into a shared terminal transcript while setting up A1. They were never committed (the scripts read `$env:SONAR_TOKEN` only, and `sonar-project.properties` is refused). Each exposed token was revoked in SonarQube and replaced; the token is now entered with `Read-Host -AsSecureString` so it is never echoed |
| B-07 | T5 (Burp Repeater) | Authorization / personal data | `ApexPost.Api/Controllers/ScansController.cs` (`History`) | Medium | **Fixed** | "Week 6 A3: hide other couriers' signature names in scan history" | Any signed-in courier could read the recipient's signature name on scans taken by another courier. Now only an admin or the courier who took the scan sees it; tracking itself stays shared |
| B-16 | T5 (Burp Proxy) | Insecure cookie | `ApexPost.Web/Program.cs`, `ApexPost.Admin/Program.cs` (antiforgery options) | Low | **Fixed** | "Week 6 A3: Secure flag on the antiforgery cookie" | `.AspNetCore.Antiforgery.*` was set without `Secure` (the antiforgery default is `CookieSecurePolicy.None`). Both apps redirect to HTTPS, so the risk was small, but the browser would also have sent the cookie over plain HTTP. Now `SecurePolicy = Always` and `HttpOnly` in both apps |
| B-08 | T5 (Burp Proxy) | Security headers | `ApexPost.Api/Program.cs` pipeline | Low | **Fixed** | "Week 6 A3: security headers on every API response" | API responses had no `X-Content-Type-Options`, `X-Frame-Options` or `Referrer-Policy`. Added `ApiSecurityHeadersMiddleware` |

## 3. The four categories

**SQL injection.** Every query goes through EF Core LINQ (parameterised) or `SqlQuery` with a `FormattableString`
(F-05). The only string-built SQL is the design-time migration wrapper (F-06). Route constraints also stop most
injection text before it reaches a controller (a tracking number must match `APX-########`). The guard test
`Sql_is_never_built_by_concatenating_or_interpolating_strings` fails on any `CommandText`, `FromSqlRaw`,
`ExecuteSqlRaw` or `SqlQueryRaw` built from strings. No real instance, so a labelled demo is on `week6-vuln-demo` (D-01).

**XSS.** No raw HTML output anywhere (F-07); encoding is the default in both Razor and Blazor; a strict CSP is the
second layer (F-03). No real instance, so a demo is on `week6-vuln-demo` (D-04).

**Insecure storage.** The token is in SecureStorage (F-08), logs are masked (F-10), admin passwords are PBKDF2
hashes in User Secrets, the admin panel keeps the API token in an encrypted HttpOnly cookie. One accepted risk:
the signature name in the offline store (F-09). Demo of the classic mistake (token in a plain file) is D-03.

**Hard-coded secrets.** None in configuration, source or history (F-11), guarded by
`Committed_configuration_files_contain_no_secrets` and `Source_code_contains_no_hardcoded_credentials`. The one
exposure happened outside Git and was handled by rotation (F-13). Demo: D-02.

## 4. Demo branch `week6-vuln-demo` (never merged)

The real code has no instance of the four categories, so the branch adds one clearly labelled example of each
(see `VULN-DEMO.md` on that branch), scans it, then fixes it. All values are fictional.

| ID | Category | Demo file | Caught by | Fix | Regression test |
|---|---|---|---|---|---|
| D-01 | SQL injection | `ApexPost.Infrastructure/VulnDemo/DemoTransactionLookup.cs` | **T1 SonarQube S2077** (Vulnerability, Major, line 16: "Use a parameterized query instead of string formatting"; security rating A → C) and **T3 CA2100** (line 16); guard test | Constant SQL with a typed `@transactionNumber` parameter | `VulnDemoTests.Sql_injection_payload_is_treated_as_data` |
| D-02 | Hard-coded secrets | `ApexPost.Infrastructure/VulnDemo/DemoCredentials.cs` | **Not** found by T1 or T4 (see below); caught by the guard test `Source_code_contains_no_hardcoded_credentials` | File deleted; settings from User Secrets only | `Source_code_contains_no_hardcoded_credentials` |
| D-03 | Insecure storage | `ApexPost.Courier.Core/VulnDemo/TempFileTokenStore.cs` | **Not** found by T1–T4; caught by the guard test `TokenStorageTests` | File deleted; the app keeps `SecureStorageTokenStore` | `TokenStorageTests.The_only_token_store_in_shared_code_is_the_in_memory_one` |
| D-04 | XSS | `ApexPost.Web/Views/VulnDemo/Echo.cshtml` | **Not** found by T1–T4; caught by the guard test `Views_and_components_never_render_raw_html` and by Burp (B-13d: the markup comes back raw) | `@Model.Text` (encoded) instead of raw output | `SqlServerWebTests.Vuln_demo_echo_html_encodes_an_xss_payload` |

**What the scans showed.** The vulnerable commit was analysed as a separate SonarQube project
(`ApexPost_VulnDemo_Vulnerable`: 1 vulnerability, security rating C) and the fixed commit as `ApexPost_VulnDemo`
(0 vulnerabilities, 0 hotspots, security rating A, quality gate passed). gitleaks scanned all 116 commits of both
states and reported no leak, so the fictional connection-string password and signing key in D-02 were not matched by
its default rules. The free tools therefore caught only the SQL injection, the one category with a dedicated rule that
works without data-flow (taint) analysis; SonarQube Community Build has no taint analysis for XSS, and the
"Sonar way core" profile raised no hotspot for the hard-coded password or the temp-folder token file. This is why the
project does not rely on scanners alone: the four guard tests in `SecurityConfigurationTests` and `TokenStorageTests`
are written for exactly these categories, fail on the vulnerable commit and pass on the fixed one.

## 5. Tests for every security fix

| Fix | Test |
|---|---|
| F-01, F-02 | `SecurityConfigurationTests.A_package_with_a_known_advisory_stays_on_its_patched_version` (and NuGet audit as a build error) |
| F-03 | `AdminSecurityHeadersTests` (2 tests), `WebIntegrationTests.Security_headers_are_added_to_mvc_responses` |
| F-04 | `UnderPostingTests` (4 tests), `SqlServerWebTests.A_manager_post_without_the_record_id_is_rejected_by_model_validation` |
| F-07, F-11 guards | `SecurityConfigurationTests` (no secrets in config or code, no raw HTML, no string-built SQL) |
| F-08 guard | `TokenStorageTests` |
| B-07 | `SecurityApiTests.A_courier_sees_the_signature_name_only_on_their_own_scans` |
| B-08 | `SecurityApiTests.Every_api_response_carries_the_security_headers` |
| B-16 | `WebIntegrationTests.The_antiforgery_cookie_is_secure_http_only_and_same_site` |
| F-15 | `WebIntegrationTests.A_form_post_without_an_antiforgery_token_is_rejected`, `Read_only_pages_accept_get_only` |

## 6. Burp testing (A3)

**Setup.** Burp Suite Community, proxy listener `127.0.0.1:8080`, Burp's embedded browser. Target scope set to
`https://localhost:7301` (API), `https://localhost:7020` (Web) and `https://localhost:7401` (admin panel) only, with
"drop out-of-scope requests" on. Tokens come from the Development-only `GET /dev/token?roles=...&courierId=...`.
Never pointed at any external site. The API requests (B-01 to B-08, B-11, B-13a, B-14) and the header checks
(B-15) are scripted in `scripts/a3-api-tests.ps1`, which sends them **through the Burp proxy** and writes a results
table; each request was then inspected in Proxy history and the interesting ones replayed and edited in Repeater.
The script was run before and after the fixes for B-07 and B-08.
The Web requests B-09, B-10, B-12 and B-13(b)(c) need a signed-in staff cookie and an antiforgery token, so they
were checked through the full MVC pipeline with the integration tests named in the Actual column (the same requests,
sent by `WebApplicationFactory`), and they run on every build.

Columns: request (what was sent, in Repeater unless noted), expected result, actual result, and for a
vulnerability the fix and re-test. Screenshots: `docs/week6/a3-<id>.png`.

| ID | Area | Request | Expected | Actual | Fix and re-test |
|---|---|---|---|---|---|
| B-01 | Auth: missing JWT | `GET /api/v2/shipments?pageSize=1`, no `Authorization` | 401 `application/problem+json` | 401 ✔ | — |
| B-02 | Auth: expired JWT | Same, with a token from `/dev/token?roles=Admin&expired=true` | 401, problem detail says the token expired | 401, detail "The access token has expired. Sign in again." ✔ | — |
| B-03 | Auth: tampered JWT | Courier token; in Decoder Base64-decode the payload, change `"role":"Courier"` to `"Admin"`, re-encode, keep the old signature; `POST /api/v2/shipments` | 401 (signature check fails) | 401 ✔ | — |
| B-04 | Auth: `alg: none` | Header changed to `{"alg":"none","typ":"JWT"}`, signature removed | 401 | 401 ✔ | — |
| B-05 | Auth: partner key | `GET /api/v2/partner/shipments/<tracking>` with no `X-Api-Key`, then a wrong key, then the right key | 401, 401, 200 without recipient details | 401, 401, 200 without recipient name, phone or address ✔ | — |
| B-06 | Role escalation (API) | Courier token: `POST /api/v2/shipments`, `DELETE /api/v2/shipments/<tracking>` | 403 for both | 403, 403 ✔ | — |
| B-07 | IDOR: another courier's scans | courier-007 delivers a shipment with signature "Sam Fictional"; replay `GET /api/v2/shipments/<tracking>/scans` with a **courier-008** token. Also upload a scan with `"courierId":"courier-007"` using the courier-008 token | Upload: 403. History: tracking visible but no signature name | **Before fix: 200 and `signatureName` visible (vulnerable)**. Upload as another courier: 403 ✔ | Fixed in `ScansController.History`; re-test (14 Dec): courier-008 gets 200 with the signature hidden; courier-007 and the admin still see it ✔ |
| B-08 | Headers (API) | Any API response in Proxy history | `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` | **Before fix: none of these headers** | `ApiSecurityHeadersMiddleware`; re-test: all three headers present ✔ |
| B-09 | IDOR: another branch (Web) | Signed in as a clerk of one branch, change `branchId` to another branch: `GET /Inventory/Index?branchId=<other branch id>`, and `GET /CounterTransactions/Label?id=<own shipment>&branchId=<other branch id>` / `?id=<other branch's shipment>` | 403 / access denied (SameBranchOnly policy); the clerk's own branch wins over the query string | Inventory: 403 ✔. Label: the clerk's own label is shown, the other branch's shipment gives 404 ✔ (tests `Staff_cannot_request_inventory_for_another_branch`, `Shipping_label_is_rendered_only_for_the_staff_members_branch`) | — |
| B-10 | Role escalation (Web) | As a clerk, replay a manager-only `POST /CounterTransactions/Reverse` (with a valid antiforgery token) | 403 | 403 ✔: the authorization filter runs before the action (test `Counter_clerk_gets_forbidden_when_posting_a_transaction_reversal`; void: `A_void_requires_the_branch_manager_role`) | — |
| B-11 | SQL injection (API) | `GET /api/v2/shipments?city=' OR '1'='1`; `GET /api/v2/shipments/APX-00000001' OR 1=1--` | 200 with 0 items; 404 (route constraint) | 200 with totalCount 0; 404 ✔ | — |
| B-12 | SQL injection (Web) | `GET /Catalog/Index?query=' OR 1=1--` and `query=%' UNION SELECT name FROM sys.tables--` | Normal page, no extra rows, no SQL error | 200, the same (empty) result as a search for a nonexistent product, no SQL error ✔. The search text never reaches SQL: `ProductCatalogueService.SearchAsync` filters the cached catalogue in memory (test `Catalog_search_treats_sql_injection_text_as_plain_search_text`) | — |
| B-13 | XSS | (a) `POST /api/v2/shipments` with `recipientName` `<script>alert(1)</script>`, then open it in the admin panel; (b) the same text in the Web counter recipient field; (c) `GET /Catalog?query=<script>alert(1)</script>`; (d) on `week6-vuln-demo`, `/VulnDemo/Echo?text=<img src=x onerror=alert(1)>` | (a)–(c) shown as text, HTML-encoded in the response; (d) before its fix the markup is reflected raw (CSP still blocks the inline handler) | (a) API stores the text as data (201); the admin panel shows it as text: Blazor encodes every value and no component uses `MarkupString` ✔; (b) Razor encodes the recipient name on the counter pages and the label ✔ (`Shipping_label_is_rendered_only_for_the_staff_members_branch` checks the encoded name); (c) the query comes back as `&lt;script&gt;alert(1)&lt;/script&gt;` ✔ (test `Catalog_search_text_is_html_encoded_when_echoed_back`). (a)–(c) are also covered by the guard test `Views_and_components_never_render_raw_html` (no `Html.Raw` or `MarkupString` anywhere); (d) see D-04 | (d) fixed by D-04 |
| B-14 | Error handling | `POST /api/v2/shipments` with broken JSON and with `<b>x</b>` in a number field | 400 `application/problem+json`, no stack trace, input not echoed as HTML | 400 `application/problem+json`, no stack trace ✔ | — |
| B-15 | Headers and cookies (Web, admin) | Responses and `Set-Cookie` in Proxy history | Web: CSP without `unsafe-inline`, `nosniff`, `X-Frame-Options: DENY`; `ApexPost.Auth` cookie `Secure; HttpOnly; SameSite=Lax`. Admin: CSP, `ApexPost.Admin` cookie `Secure; HttpOnly; SameSite=Strict`. HSTS: not sent in Development by design (a dev certificate must not be pinned); `UseHsts()` is on in every other environment | Web: CSP `default-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; form-action 'self'`, nosniff, DENY ✔. **The antiforgery cookie had `HttpOnly; SameSite=Strict` but no `Secure` flag** (B-16). Admin: CSP `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; ...`, nosniff, DENY ✔. Re-test after B-16 (14 Dec): both antiforgery cookies `secure; samesite=strict; httponly` ✔ | B-16 |
