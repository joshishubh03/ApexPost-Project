# Week 10 design: offline counter, push alerts, secure storage and the Courier migration

This file describes how the Week 10 parts are built. Decisions and my measurements are in
[DECISIONS-W10.md](DECISIONS-W10.md). The migration assessment is in
[MIGRATION-ASSESSMENT.md](MIGRATION-ASSESSMENT.md).

## 1. How a change made offline reaches SQL Server (Part B)

```mermaid
flowchart LR
    subgraph Phone["Branch app (phone, airplane mode allowed)"]
        VM["ViewModel<br/>(create shipment / change status / save intake)"]
        DS["OfflineShipmentDataService<br/>IntakeStore"]
        CB[("Couchbase Lite<br/>shipments · intakes · outbox<br/>notifications · meta")]
        OS["OutboxSender<br/>one at a time, oldest first"]
        VM --> DS
        DS -- "1. save locally" --> CB
        DS -- "2. add outbox entry<br/>(id = new GUID)" --> CB
        CB -- "3. change listener:<br/>Waiting to send (n)" --> VM
        OS -- "4. read oldest Waiting entry" --> CB
    end
    T{{"Triggers: ConnectivityChanged → Internet,<br/>app resumed, Send now, new entry,<br/>retry timer"}} --> OS
    subgraph Server["ApexPost API (lab VM)"]
        MW["IdempotencyMiddleware"]
        IK[("IdempotencyKeys")]
        C["ShipmentsController v2 /<br/>IntakesController"]
        DB[("SQL Server<br/>CourierShipments · Intakes")]
        MW -- "key seen? replay first answer" --> IK
        MW --> C --> DB
    end
    OS -- "5. HTTPS + Bearer<br/>Idempotency-Key: entry id<br/>X-Device-Id: device GUID<br/>If-Match: row version (status)" --> MW
    MW -- "6. 201/200 (or replay)" --> OS
    OS -- "7. delete entry, save server copy" --> CB
```

What the sender does with each answer:

| Answer | What happens to the entry | User sees |
|---|---|---|
| 2xx, or a replay (`Idempotent-Replayed: true`) | removed from the outbox; the server's shipment (with its new `version`) replaces the cached one; later entries of the same shipment get the new version as `If-Match` | "5 changes sent" banner + notification (PN6) |
| No connection, timeout, 429, 5xx | `Attempts + 1`; next try after 2, 4, 8, 16 … s, at most 5 min (429 uses `Retry-After`); the queue stops there so order is kept | "Waiting (tried n×)" |
| 400, 403, 404, 422 | `State = Failed`, `LastError` = the API's reason; never retried automatically | notification "A change was not accepted"; Sync page: Try again / Discard |
| 409 with `current` | `State = Conflict`; the server's shipment is stored in the entry | notification "Conflict" (PN6); Sync page shows both versions (OF6) |
| 401 | sending pauses (`IsPaused`), the session ends, the user signs in again, sending resumes | sign-in page "Session expired" |

**One sender at a time.** `OutboxSender` holds a `SemaphoreSlim(1,1)` and uses `WaitAsync(0)`. A trigger that
arrives while a send is running returns at once and is remembered, so the sender looks again when it finishes. Two
sends never overlap, and no entry is left behind.

**Order.** The oldest waiting entry decides. While it waits for its next try, newer entries wait behind it, so a status
change can't reach the API before the shipment it belongs to. When the connection returns, the app starts or resumes,
or the user signs in, that wait is skipped.

**Exactly once.** Every request carries `Idempotency-Key` = the outbox entry's GUID (for an intake it is also the
intake record's id). `IdempotencyMiddleware` inserts the key into `IdempotencyKeys` before the controller runs:
- a duplicate insert means the request was seen before: the stored status, body and `Location` are returned again
  and no second row is created;
- a key whose first request is still running gets `409` + `Retry-After: 2`;
- a key reused for a different method or path gets `422`.

**Conflicts.** The API returns the row version as `version` (base64). A status change made offline is queued with the
version the phone last saw and sent as `If-Match`. If someone changed the shipment on the server in between, the API
answers `409` with the server's shipment in the ProblemDetails `current` extension. The Sync page offers:
- **Keep server's version:** drop my change and cache the server copy;
- **Send mine again:** back to Waiting with `If-Match` = the server's version.

"Send mine again" and "Try again" (Failed) replace the entry with a new one that has a new id. The API stored its first
answer for the old key and would replay that `409` or `4xx` for ever. Automatic retries keep the old key.

### Couchbase Lite data layer (OF1, OF7)

The layers follow the Couchbase MAUI 10 MVVM Service Layer Guide: `CouchbaseDatabase` (one instance) → repository
interfaces (`Offline/Repositories.cs`) → services (`OfflineShipmentDataService`, `OutboxService`, `IntakeStore`,
`NotificationCenter`, `BranchDirectory`) → ViewModels. No ViewModel references Couchbase.

| Collection | Document | Indexed / filtered properties |
|---|---|---|
| `shipments` | cached `Shipment` (id = tracking number), phone masked (D3) | `idx_shipments_tracking` (trackingNumber), `idx_shipments_status` (status) |
| `intakes` | `IntakeRecord` (id = GUID) | `idx_intakes_tracking` (trackingNumber) |
| `outbox` | `OutboxEntry`: id, operation, payload, created, attempts, last error, state, next attempt, expected version, server copy | `idx_outbox_state_created` (state, createdAt) |
| `notifications` | `AppNotification`, last 50 kept | `idx_notifications_received` (receivedAt) |
| `meta` | small values: "shipments last updated", branch list | — |

- **Android activation.** On Android, `Couchbase.Lite.Support.Droid.Activate(this)` runs in `MainApplication.OnCreate`, before `base.OnCreate()`. .NET MAUI creates `App` there, before `MainActivity` exists, so activating in `MainActivity` would be too late for the singleton.
- **Disposal.** The database is disposed when the window is destroyed on Windows. On Android the system ends the process, and each save is already committed.
- **Live updates (OF7).** The outbox count and the lists (Shipments, Sync, Notifications, Settings, the bottom-bar badge) update through `Collection.AddChangeListener`, not polling:
  - `CouchbaseDatabase.Listen` returns an `IDisposable` that calls `ListenerToken.Remove()`;
  - pages start their listeners in `OnAppearing` and dispose them in `OnDisappearing`.

## 2. How a Firebase message reaches the phone and the Notifications page (Part A)

```mermaid
flowchart TD
    FC["Firebase Console<br/>Messaging → New campaign / Send test message<br/>(to the copied token or topic branch-PNQ-01)<br/>custom data: trackingNumber = APX-…"] --> FCM["Firebase Cloud Messaging"]
    FCM --> Q{"App state on the phone"}
    Q -- "closed or in the background" --> SH["Android shows it in the notification shade<br/>(channel shipment_updates / branch_announcements)"]
    SH -- "tap" --> MA["MainActivity (SingleTop)<br/>OnCreate / OnNewIntent → FirebaseCloudMessagingImplementation.OnNewIntent"]
    MA --> NT["NotificationTapped → PushService.OnNotificationTapped<br/>saved (read) in Couchbase notifications;<br/>title and text only if sent as custom data"]
    NT --> R{"trackingNumber?"}
    R -- "yes" --> D["Shell: //shipments/shipment-details?trackingNumber=…<br/>(after the saved session resumes)"]
    R -- "no" --> NP["Notifications page"]
    Q -- "open (foreground)" --> NR["NotificationReceived → PushService.OnMessageReceived"]
    NR --> NC["NotificationCenter.Add → Couchbase notifications (last 50)"]
    NC --> B["NotificationBanner at the top of the page, 4 s<br/>tap → shipment details"]
    NC --> BB["Bottom bar: Alerts (n) via change listener"]
    APP["App's own events (PN6):<br/>n changes sent · Failed 400 · Conflict 409 · offline / back online"] --> NC
```

- **Initialisation.** `CrossFirebase.Initialize(activity, () => Platform.CurrentActivity)` runs once in the Android `OnCreate` lifecycle hook in `MauiProgram`.
  - `google-services.json` is a `GoogleServicesJson` item, included only if the file exists. The file is git-ignored; `google-services.sample.json` has placeholders.
  - The API has no Firebase package or key.
- **Token (PN1).** `CheckIfValidAsync` runs when alerts are on and raises `TokenChanged`.
  - The token is held in memory only. Settings shows `…` + its last 6 characters, and "Copy token" puts it on the clipboard for the Console.
  - The topic is `branch-<branch code>`, with a Settings switch that subscribes and unsubscribes.
- **Permission and channels (PN2).**
  - `POST_NOTIFICATIONS` is asked for when the Settings switch is turned on, not at launch. After a refusal the switch goes back off, the reason is shown, and "Open settings" opens the app's Android settings.
  - Both channels are created in `PushService.InitializeAsync` before any message: Shipment updates (high) and Branch announcements (default). The manifest sets `shipment_updates` as the default channel for background messages.
- **Foreground (PN4).** The plugin's own local notification is replaced (`ShowLocalNotificationAction`) so that a message that arrives while the app is open becomes the in-app banner, not a second notification. A data-only message that arrives in the background still gets a notification on the right channel.
- **Windows.** `PushService.IsSupported` is false, because the Firebase packages are referenced for the Android target only.
  - Settings and the Notifications page say "Firebase messages are available on Android only".
  - The Notifications page and the app's own notifications work the same on Windows.

## 3. Secure storage (Part C)

| Requirement | Code |
|---|---|
| SC1 token storage | `Security/TokenStorageService.cs`: the only class that stores tokens, in `SecureStorage` under one key (access token, refresh-token slot, expiry, user). `AuthTokenHandler` (a `DelegatingHandler` on the app's one `HttpClient`) adds `Authorization: Bearer` from it. `MigrateFromPreferencesAsync` runs once at start-up: any token found in Preferences (Weeks 7–9 kept it in memory only, so normally none) is moved, then the Preferences keys are deleted |
| SC2 failure handling | `LoadAsync`: if `SecureStorage` throws or returns unreadable data, the stored values are removed and the sign-in page shows "Your saved sign-in could not be read…"; nothing crashes |
| SC3 device id | `Security/DeviceIdentity.cs`: a GUID created on first launch, kept in SecureStorage, sent as `X-Device-Id` with every outbox request and stored in `dbo.Intakes.DeviceId`; Settings shows `…` + the last 6 characters |
| SC4 Android backup | `android:allowBackup="false"` (kept from Week 8), and `Resources/xml/data_extraction_rules.xml`, which also excludes everything from a phone-to-phone transfer on Android 12 and later |

**SC4 choice.** I kept `android:allowBackup="false"` rather than writing backup rules that exclude single files.

- SecureStorage keys live in the Android Keystore, which is never backed up. If the encrypted preferences file were restored onto a new phone, it could not be decrypted, which is exactly the SC2 failure.
- The Couchbase file and the intake photos contain customer data, which should not go to a cloud backup either.
- With nothing backed up, a new phone simply signs in again and downloads fresh data. The only thing lost is unsent outbox entries on a lost phone, which a backup would not make safe anyway.

### SC5: OWASP Mobile Top 10 (2024) M1, M9 and M10

| OWASP risk | What it means here | Where the code deals with it |
|---|---|---|
| **M1 Improper Credential Usage** | Tokens, passwords and keys must not be hard-coded, logged or stored in plain files | `TokenStorageService` (SecureStorage only), `AuthTokenHandler` (token never in a message or log), `SignInViewModel` clears the password after sign-in; the integration test `Source_code_contains_no_hardcoded_credentials` (the sample-mode password is now built from the user name); `google-services.json` git-ignored, only `google-services.sample.json` committed; the FCM token is kept in memory and shown as its last 6 characters |
| **M9 Insecure Data Storage** | Data at rest on the device | Couchbase Lite Community Edition is not encrypted, so it holds no secret: `PhoneMask` stores the recipient phone masked in the shipments cache (a waiting new shipment keeps the full number in the outbox until it is sent), old cache is pruned after `KeepCacheDays` (D3), notifications are capped at 50, intake photos are deleted after the kept period (Week 9 D2); `allowBackup="false"` |
| **M10 Insufficient Cryptography** | Home-made or weak crypto, keys kept next to the data | No custom crypto: SecureStorage uses the Android Keystore (AES-GCM through EncryptedSharedPreferences) and DPAPI on Windows; the API uses HTTPS and signed JWTs; the row version and idempotency keys are identifiers, not secrets |

Nothing in logs or messages: the outbox shows the API's reason text only, never headers; `SendResult` carries no
token; Firebase errors show the exception type, not the token.

## 4. Service lifetimes (F-4)

### ApexPost Courier (migrated app, `courier-maui/ApexPost.Courier/MauiProgram.cs`)

| Registration | Lifetime | Why |
|---|---|---|
| `IToastService` → `ToastService` | Singleton | Stateless wrapper over the toolkit toast |
| `IDeviceInfoService` → `DeviceInfoService` | Singleton | Stateless; device info does not change while the app runs |
| `IFileShareService` → `FileShareService` | Singleton | Stateless; writes a temp file and calls `Share` |
| `IDeviceInfo`, `IConnectivity`, `IShare`, `IFileSystem` (`.Current` / `.Default`) | Singleton | .NET MAUI's own single instances, registered so classes receive them through constructors (testable) |
| `IDeliveryStore` → `DeliveryStore` | Singleton | Holds the 6 deliveries loaded once, so "Mark as delivered" on the details page is seen by the list |
| `INavigationService` → `ShellNavigationService` | Singleton | Stateless wrapper over `Shell.Current` |
| `IMessenger` → `WeakReferenceMessenger.Default` | Singleton | One messenger for the app; it holds recipients weakly |
| `AppShell` | Singleton | One window, one shell; `App.CreateWindow` receives it through the constructor |
| `DeliveriesPage` + `DeliveriesViewModel` | Transient | Shell creates the page from DI; state belongs to the page instance; the view model unregisters from the messenger in `Dispose` when the page's handler is removed |
| `DeliveryDetailsPage` + `DeliveryDetailsViewModel` | Transient | A new page for every delivery opened (`IQueryAttributable` receives it) |

No `IPlatformApplication.Current.Services` lookup is used. Platform code uses partial classes: the shared half is in
`Services/` and the platform half is in `Platforms/Android/Services` and `Platforms/Windows/Services`. I chose
partial classes over `#if` so that each platform's code is in its own file and the shared file stays readable.

### Branch app (no DI container since Week 7; `Services/AppServices.cs`)

Everything in `AppServices` is created once, when `App` starts, and lives as long as the app (singleton in effect):
- `CouchbaseDatabase` (OF1), the repositories, `OutboxService`, `OutboxSender` (the single sender), `NotificationCenter`, `ConnectivityMonitor`, `PushService`, `TokenStorageService`, `DeviceIdentity`;
- the Week 9 services.

Pages and ViewModels are created new each time Shell shows them (transient in effect), through `PageRouteFactory`.

The one exception to constructor passing is in two XAML controls, `NotificationBanner` and `BottomBar`. XAML creates
them, so they cannot take constructor arguments, and they read `NotificationCenter` from a static property that
`App` sets once at start-up.

## 5. What is kept on the device (D3, summary)

| Data | Where | Kept |
|---|---|---|
| Shipments (tracking number, status, weight, name, address, city, version, times) | Couchbase `shipments` | until not changed for `KeepCacheDays` (default 7) |
| Recipient phone | Couchbase `shipments` | masked, last 4 digits only |
| Outbox payloads (the full request, including the phone for a new shipment) | Couchbase `outbox` | until the API accepted it, or the user discards it |
| Notifications | Couchbase `notifications` | last 50 |
| Tokens, device id | SecureStorage | until sign-out / expiry / reinstall |
| FCM token | memory only | — |
