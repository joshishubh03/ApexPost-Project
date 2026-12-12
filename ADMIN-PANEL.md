# ApexPost Admin panel (Week 6 Part B)

`ApexPost.Admin` is a Blazor Web App that lets staff manage shipments without calling the API by hand. It is a
**frontend only**: every read and write goes through `ApexPost.Api`, using the Week 4 NSwag client
(`ApexPost.Client`). The project has no reference to Infrastructure or EF Core, so it cannot reach the database.

## Run it

```powershell
# 1. One-time: create the admin user in the API's User Secrets (only a PBKDF2 hash is stored)
./scripts/set-admin-user.ps1 -UserName admin

# 2. Start the API, then the admin panel (two terminals)
dotnet run --project ApexPost.Api --launch-profile https      # https://localhost:7301
dotnet run --project ApexPost.Admin --launch-profile https    # https://localhost:7401
```

## Decisions

| Decision | Choice | Why |
|---|---|---|
| Hosting model | Blazor Web App, **interactive server** rendering, prerendering off | The API token never reaches the browser: it stays in the server-side circuit and in an encrypted cookie. No CORS needed because the browser never calls the API. Prerendering is off so each page calls the API once. |
| Sign-in pages | **Static SSR** forms (`[ExcludeFromInteractiveRouting]`) | Setting and clearing a cookie needs a real HTTP request; forms get antiforgery tokens automatically. |
| API access | Week 4 **NSwag client** (`IApexPostApiClient`) created per page call by `AdminApi` with the admin's bearer token | Reuses the typed contract; request types (`CreateShipmentRequest`, `UpdateShipmentRequest`) are the form models, so their DataAnnotations also run in the form. |
| Sign-in endpoint | New `POST /api/auth/token` on the API, kept out of the partner OpenAPI document | The panel needs a real user name and password check (B1). Users are configuration (`Auth:Users` in User Secrets) with PBKDF2 hashes; failures return one generic 401; 5 attempts per minute per IP (429). |
| Session | Encrypted HttpOnly, Secure, SameSite=Strict cookie holding the JWT; **expires with the token** (30 min), no sliding renewal | The panel never keeps a session that the API would reject. |
| Styling | Plain CSS (`wwwroot/app.css`), no component library | No extra packages to audit (A2) and no third-party scripts, so the CSP can stay `script-src 'self'`. |
| Security headers | CSP, `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy`, HSTS outside Development | Tested with Burp in A3. `style-src` allows inline styles for Blazor's reconnect dialog only. |
| Observability | Same Serilog + OpenTelemetry setup as the API | `HttpClient` sends `traceparent`, so one trace shows **Admin → API → SQL**. |

## Features

| Area | Screens | API calls |
|---|---|---|
| Sign-in / sign-out | `/account/login`, `/account/logout` | `POST /api/auth/token` |
| Dashboard | `/` - shipment counts per status | `GET /api/v2/shipments?status=…&pageSize=1` |
| Shipments: list | `/shipments` - status and city filters, paging (20 per page) | `GET /api/v2/shipments` |
| Shipments: create | `/shipments/new` | `POST /api/v2/shipments` |
| Shipments: details | `/shipments/{trackingNumber}` - details, scan history | `GET /api/v2/shipments/{tn}`, `GET …/scans` |
| Shipments: update | `/shipments/{tn}/edit` (weight, recipient) and status change on the details page | `PUT /api/v2/shipments/{tn}`, `PATCH …/status` |
| Shipments: delete | Delete with a confirmation step on the details page | `DELETE /api/v2/shipments/{tn}` |
| Scans | Read-only history on the details page (scans are uploaded by courier devices) | `GET …/scans` |

Not in the panel: scan upload (a Courier-role operation from devices) and the partner tracking endpoint (partner API
key, not a staff feature).

## Errors (B3)

`AdminPageBase` wraps every API call; `ApiProblem` reads the Problem Details body; `ApiErrorAlert` shows it.

| API answer | What the admin sees |
|---|---|
| 400 ValidationProblemDetails | Each error under its input (`ServerValidation` maps `weightKg` → `WeightKg`) plus a summary |
| 401 | Redirect to sign-in with "Your session has expired. Sign in again." (old cookie removed) |
| 403 | "Your account is not allowed to do this." |
| 404 | "That item was not found. It may have been deleted." |
| 409 | "This change conflicts with the current state of the data." plus the API's detail, for example "Only shipments that are still Created can be deleted." |
| 5xx | Generic message plus the API's `traceId` as a reference |
| API not running | "The ApexPost API cannot be reached…" |

## Expired token (viva)

1. The cookie is issued with `ExpiresUtc` = the token's expiry and no sliding renewal, so normally both end together:
   the next navigation is unauthenticated and `[Authorize]` sends the admin to `/account/login`.
2. If the API rejects the token earlier (for example the signing key was rotated), the API answers **401**.
   `AdminPageBase` catches it and does a full-page redirect to `/account/login?expired=true&returnUrl=…`.
3. The sign-in page deletes the old cookie, shows "Your session has expired", and after sign-in returns to the page
   the admin was on. Only local return URLs are followed (no open redirect).

## Screenshots (`docs/week6/`)

`b-login.png`, `b-dashboard.png`, `b-list.png`, `b-create-validation.png`, `b-details-scans.png`,
`b-edit.png`, `b-409-conflict.png`, `b-session-expired.png`.
