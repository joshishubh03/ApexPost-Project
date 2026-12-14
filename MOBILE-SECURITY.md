# Mobile security: the courier app (Week 6)

The courier app is the .NET MAUI project `ApexPost.Courier` (Android and Windows), built on `ApexPost.Courier.Core`
(API client, authentication) and `ApexPost.Courier.Offline` (Couchbase Lite offline store and outbox). This page
reviews it against the OWASP MASVS areas that apply to it. Server-side findings are in
[SECURITY-FINDINGS.md](SECURITY-FINDINGS.md).

| Area (MASVS) | Control in ApexPost | Where | Status |
|---|---|---|---|
| **Storage**: credentials | The JWT is stored only in MAUI `SecureStorage` (Android Keystore-backed encrypted preferences, Windows DPAPI), never in Preferences, files or the offline database. The shared code may keep it in memory only | `Services/PlatformServices.cs` (`SecureStorageTokenStore`), `Courier.Core/Auth/TokenAndSession.cs` (`InMemoryTokenStore`) | ✔ Guarded by `TokenStorageTests` |
| **Storage**: personal data | Offline scans are kept in Couchbase Lite under `FileSystem.AppDataDirectory` (app-private). A Delivered scan includes the recipient's signature name. Couchbase Lite Community has no database encryption, and synced scans stay on the device marked `Synced` | `MauiProgram.cs` (`CourierDatabase`), `Courier.Offline.Domain/Domain/ShipmentScan.cs` | ⚠ **Accepted risk** (F-09): app-private storage, backups disabled, device encryption expected (MDM). Follow-ups: purge synced Delivered scans after a short retention period; Couchbase Lite Enterprise encryption if the risk changes |
| **Storage**: backups | `android:allowBackup="false"`: the token and offline database are not copied to cloud or ADB backups | `Platforms/Android/AndroidManifest.xml` | ✔ |
| **Storage**: logs | The app logs through `ILogger`; the token is never logged (`AuthHeaderHandler` reads it but never writes it). The Debug logger is added in `DEBUG` builds only | `Courier.Core/Auth/TokenAndSession.cs`, `MauiProgram.cs` | ✔ |
| **Network**: TLS | Base URLs are `https://` only; `android:usesCleartextTraffic="false"` blocks plain HTTP | `appsettings.json`, `AndroidManifest.xml` | ✔ |
| **Network**: certificate validation | `DEBUG` builds accept the ASP.NET Core development certificate **only** for loopback and the emulator host `10.0.2.2`; every other host, and every Release build, uses normal validation (the callback is not compiled into Release) | `Services/PlatformServices.cs` (`DevelopmentCertificates`, inside `#if DEBUG`) | ✔ |
| **Network**: certificate pinning | Not implemented: the API's production certificate and host are not decided yet | — | Planned for production (pin the public key, with a backup pin) |
| **Auth**: session | Short-lived JWT (30 minutes in configuration). On any 401 the handler clears the stored token and raises `SignedOut`, so the app returns to the login page; the Sign out button also clears SecureStorage. An expired token is refused before it is stored | `TokenAndSession.cs` (`AuthHeaderHandler`, `SessionEvents`) | ✔ |
| **Auth**: authorization | The API never trusts the courier ID in a request body: a scan uploaded under another courier's ID is 403, and other couriers' signature names are hidden (B-07) | `ScansController` | ✔ Tested in `SecurityApiTests` |
| **Platform**: secrets in the app | The app package contains no API keys or secrets. It uses a JWT issued for that courier (in development from the API's `/dev/token`), checked on entry for the Courier role, a `courierId` claim and expiry | `appsettings.json`, `Pages/LoginPage.cs` | ✔ Guarded by `SecurityConfigurationTests` |
| **Auth**: development sign-in | The "Get development token" button only works against a Development API (the `/dev/token` endpoint does not exist in other environments). A production build needs a real courier sign-in flow (for example the API's `/api/auth/token` with courier accounts) | `Pages/LoginPage.cs`, `ApexPost.Api/Program.cs` | Known limitation of the training app |
| **Resilience** | Retries with back-off, timeouts and a circuit breaker; uploads are idempotent (scan IDs), so a retry after a lost response cannot duplicate scans | `appsettings.json` (`Api:Resilience`), `OutboxService` | ✔ |
| **Code**: release build | Release builds drop the development-certificate callback and the Debug logger. Obfuscation and root/jailbreak detection are not used; the app holds no secret that they would protect | `.csproj`, `#if DEBUG` blocks | Accepted |

## Insecure storage demo

The classic mobile mistake, a token written to a plain file, is shown and fixed on the `week6-vuln-demo` branch
(D-03 `TempFileTokenStore`, SECURITY-FINDINGS.md section 4). The regression test
`TokenStorageTests.The_only_token_store_in_shared_code_is_the_in_memory_one` fails if such a store is added to the
shared courier code again.
