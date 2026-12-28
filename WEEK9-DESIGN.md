# Week 9: Branch Operations Toolkit – design

The Weeks 7–8 Branch App ([MAUI-DESIGN.md](MAUI-DESIGN.md)) becomes the branch team's daily tool: seven counter and
back-office use cases on top of a modernised app (CommunityToolkit.Mvvm, compiled bindings everywhere, URI-based
Shell routes with query parameters, Light / Dark / System themes). The decisions D1–D8 and their measurements are in
[DECISIONS.md](DECISIONS.md), written separately.

Packages (no others): `CommunityToolkit.Mvvm` 8.4.2, `CommunityToolkit.Maui` 15.0.1 and one barcode library,
`ZXing.Net.Maui.Controls` 0.10.4 (D1). `Microsoft.Maui.Controls` stays on the installed workload's version
(`$(MauiVersion)`, 10.0.110); Toolkit 15 needs 10.0.90 or later. An earlier attempt pinned 10.0.90, which is older
than the workload and made the Windows flyout collapse when a page was pushed. A second cause was found while taking
the Windows screenshots: the flyout menu items set `Shell.Current.FlyoutIsPresented = false`, which on Windows (where
the flyout is locked open) collapses it to a thin rail; this is now done only when `FlyoutBehavior` is `Flyout`
(phones). The API is unchanged.

## 1. Project structure (new in Week 9)

```
ApexPost.Branch/
  Navigation/Routes.cs        route names, query parameter names, PageRouteFactory
  Behaviors/                  TrackingNumberBehavior, NumericRangeBehavior
  Converters/                 5 new value converters (plus StatusToColor, StatusToText from Weeks 7-8)
  Models/                     IntakeRecord, DispatchBag, BagItem, BranchInfo, GeoPoint, LocationFix, CsvRowState, ...
  Services/                   PermissionGate, LocationService, PhotoService, IntakeStore, BagService,
                              BranchDirectory, BarcodeImageService, ScanFeedbackService, CsvShipmentParser,
                              AppSettings, MeasurementLog, JsonFileStore
  ViewModels/                 Scanner, Intake, DispatchBag, BagSummary, Label, CsvImport, BranchFinder, DayReport
  Views/                      one page per route
  Resources/Raw/branches.json 10 ApexPost branches (name, city, address, phone, hours, latitude, longitude)
  Platforms/Windows/Package.appxmanifest   webcam and location capabilities
samples/shipments.csv         14 rows for UC5 (see samples/README.md)
```

The hand-written `Mvvm/ObservableObject.cs`, `RelayCommand.cs` and `AsyncRelayCommand.cs` are deleted (they stay in
Git history). `ViewModelBase` remains as the app's shared screen state, now built on the Toolkit's `ObservableObject`.

## 2. Shell routes

The four flyout items keep their absolute routes (`//dashboard`, `//shipments`, `//newshipment`, `//settings`). The
pages below are registered in `AppShell.xaml.cs` with `Routing.RegisterRoute(route, new PageRouteFactory(...))`: the
factory builds the page with its ViewModel and the app's services, because the app has no DI container. No page is
created with `new XxxPage(data)` any more; every navigation is a `GoToAsync` URI.

| Route | Page | Parameters | Who navigates there |
|---|---|---|---|
| `shipment-details` | ShipmentDetailsPage | `trackingNumber` (string) | Shipments list, search box, scanner (`../shipment-details`), new shipment after save |
| `shipment-edit` | ShipmentEditPage | `trackingNumber` (edit) or `newTrackingNumber` (create, pre-filled) | Details "Edit"; scanner "Create shipment" (`../shipment-edit`) |
| `scanner` | ScannerPage | `purpose` = `find` \| `intake` \| `bag` | Bottom bar "Scan", dashboard, flyout (`find`); intake page (`intake`); bag page (`bag`) |
| `intake` | IntakePage | `trackingNumber`; receives `scanned` back from the scanner | Details "Receive at counter" |
| `dispatch-bag` | DispatchBagPage | receives `scannedCount` back from the scanner | Dashboard, flyout; bag summary "Start a new bag" (`../dispatch-bag`) |
| `bag-summary` | BagSummaryPage | `bag` (a `DispatchBag` object, ShellNavigationQueryParameters) | Bag page "Close bag" (`../bag-summary`) |
| `label` | LabelPage | `trackingNumber` (optional; without it the page is a QR generator) | Details "Label", dashboard, flyout |
| `csv-import` | CsvImportPage | – | Dashboard, flyout |
| `branch-finder` | BranchFinderPage | – | Dashboard, flyout |
| `day-report` | DayReportPage | – | Dashboard, flyout |

The three forms of passing data:

1. **Simple query parameters**: `shipment-details?trackingNumber=APX-12345678`. The value is escaped with
   `Uri.EscapeDataString` and read in the ViewModel with `IQueryAttributable.ApplyQueryAttributes`.
2. **A complex object**: "Close bag" calls
   `GoToAsync("../bag-summary", new ShellNavigationQueryParameters { ["bag"] = dispatchBag })`. The summary's
   ViewModel receives the `DispatchBag` (items, start and end time, limit, duplicates and unknown parcels rejected).
   ShellNavigationQueryParameters are used once and then cleared, so the object is not applied again when the page
   reappears.
3. **Returning a result**: the scanner in `intake` mode calls
   `GoToAsync("..", new ShellNavigationQueryParameters { ["scanned"] = value })`; the intake ViewModel's
   `ApplyQueryAttributes` receives `scanned` and checks it against its tracking number. In `bag` mode "Done" returns
   `scannedCount` the same way.

Relative routes: `..` goes back (save, cancel, scanner results); `../route` replaces the current page (the scanner is
replaced by the details or create page, so Back returns to where the scan started; "Close bag" replaces the bag page
by its summary; "Start a new bag" replaces the summary). ViewModels never touch pages: they only call `GoToAsync`.

### Pass the object or pass the ID (D6, implementation)

- **ID only, reload from the API**: details, edit, intake and label get `trackingNumber` and load the shipment, so they
  always show the current status after an edit, a status change by a courier, or a delete elsewhere.
- **Whole object**: the bag summary gets the `DispatchBag`. It is a snapshot of what was scanned, it exists only on
  the device (the API has no bags), and reloading 20 shipments would only slow the summary down.

## 3. Toolkit migration

Before (Weeks 7–8, `SignInViewModel`):

```csharp
public sealed class SignInViewModel : ViewModelBase
{
    private string userName = string.Empty;

    public SignInViewModel(AppServices services, string? infoMessage = null) : base(services)
    {
        SignInCommand = new AsyncRelayCommand(SignInAsync, CanSignIn);
    }

    public AsyncRelayCommand SignInCommand { get; }

    public string UserName
    {
        get => userName;
        set
        {
            if (SetProperty(ref userName, value ?? string.Empty))
            {
                SignInCommand.NotifyCanExecuteChanged();
            }
        }
    }
    // ... the same again for Password and InfoMessage (+ HasInfo)
}
```

After (Week 9):

```csharp
public sealed partial class SignInViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string UserName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInfo))]
    public partial string? InfoMessage { get; private set; }

    public bool HasInfo => !string.IsNullOrEmpty(InfoMessage);

    [RelayCommand(CanExecute = nameof(CanSignIn), AllowConcurrentExecutions = false)]
    private async Task SignInAsync() { ... }
}
```

What the generators are used for:

| Feature | Where |
|---|---|
| `[ObservableProperty]` on partial properties (custom accessor visibility such as `private set`) | every ViewModel |
| `[RelayCommand]` sync and async | every ViewModel; `BottomBar` uses `AsyncRelayCommand<string>` directly |
| `CanExecute` + `[NotifyCanExecuteChangedFor]` | sign-in, shipment form (Save, Delete), paging, scanner manual entry, bag "Add" / "Close bag", CSV import, report export |
| `AllowConcurrentExecutions = false` | every command that calls the API or the camera / GPS (a double tap can't send twice) |
| Cancellation | `ImportAsync(CancellationToken)` with `IncludeCancelCommand = true` → `ImportCancelCommand` on the Cancel button; FileSaver exports take the command's token |
| `[NotifyPropertyChangedFor]` | computed properties: `HasError`, `IsNotBusy`, `HasPhoto`, `NotesCounterText`, `IsEditMode`, `Title`, ... |
| `partial void OnXChanged` | Settings write each choice to Preferences; the form clears a field's API error when the field changes |

`<LangVersion>preview</LangVersion>` is set in the Branch project only, because the Toolkit generates the partial
properties with the C# `field` keyword.

### Toolkit behaviors, converters and FileSaver

- `EventToCommandBehavior` runs `Appearing` → `AppearingCommand` / `LoadCommand` on the dashboard, details, scanner,
  dispatch bag, branch finder and report pages, and `SelectionChanged` → `SelectBranchCommand` on the branch list.
  Toolkit behaviors don't inherit the BindingContext, so each one binds it explicitly:
  `BindingContext="{Binding BindingContext, Source={x:Reference ThisPage}, x:DataType=ContentPage}"`.
- Toolkit converters: `IsStringNotNullOrEmptyConverter` (replaces our own HasTextConverter), `IsNotNullConverter`,
  `IsNullConverter`, `InvertedBoolConverter` (replaces our own).
- `FileSaver.Default.SaveAsync` saves the end-of-day CSV (UC7) and the measurements CSV.

## 4. Compiled bindings

Every page, ContentView (including the four controls) and DataTemplate declares `x:DataType`, and the project file
makes the binding warnings errors:

```xml
<WarningsAsErrors>$(WarningsAsErrors);XC0022;XC0025</WarningsAsErrors>
<MauiEnableXamlCBindingWithSourceCompilation>true</MauiEnableXamlCBindingWithSourceCompilation>
```

Bindings with a `Source` declare their own type, e.g. a button inside an item template that calls a command on the
page's ViewModel:
`Command="{Binding RemoveCommand, Source={RelativeSource AncestorType={x:Type vm:DispatchBagViewModel}}, x:DataType=vm:DispatchBagViewModel}"`.
The status Picker's `ItemDisplayBinding` declares `x:DataType=models:ShipmentStatus`.

Two-way bindings: the shipment form, every Settings option (Pickers, Steppers, Switches), the intake form (condition
Picker, notes Editor), the report date, the branch city Picker, the QR text, and the manual entry fields. The custom
behaviors report validity back with `OneWayToSource` bindings.

StringFormat: weight (`{0:0.00} kg`), local dates and times (`{0:g}`, `{0:T}`, DatePicker `Format="D"`), accuracy
(`±{0:0} m`), progress and counts with MultiBinding (`{0} of {1} imported`, `{0} / {1}` in the bag). Coordinates and
distances go through converters.

## 5. Converters and behaviors

| Own converter | Input → output | Used on |
|---|---|---|
| PhotoPathToImageSourceConverter | file path → `ImageSource`, placeholder picture when there is none | intake page, details intake card |
| CoordinatesToTextConverter | `GeoPoint` → `18.5204° N, 73.8567° E` | intake, details, branch finder, report |
| DistanceToTextConverter | metres → `850 m` / `2.4 km` / `145 km` | branch finder |
| CsvRowStateToColorConverter | `CsvRowState` → pill colour | CSV preview |
| BagFillToColorConverter | count / limit → green, amber from 80 %, red when full | bag page, scanner bag counter |
| StatusToColorConverter, StatusToTextConverter | (Weeks 7–8) shipment status → colour / text | status badge, status Picker |

| Behavior | What it does | Used on |
|---|---|---|
| TrackingNumberBehavior (Entry) | upper-cases, keeps only the valid beginning of `APX-########` (typing digits first adds `APX-`), red text until complete, `IsValid` → ViewModel | shipment form, scanner manual entry, bag manual entry |
| NumericRangeBehavior (Entry) | red text while the value is not a number in [Minimum, Maximum]; accepts `2.5` and `2,5`; `IsValid` → ViewModel | shipment weight (0.1–70 kg, the API's range) |

Both behaviors set the error colour while invalid and clear their local value when valid, so the themed style comes
back (a fixed colour would stop the field following the theme).

## 6. Use cases

Permissions are asked for by `PermissionGate` at the moment the feature is used, never at start-up. It returns
Granted, Denied (asking again shows the system dialog), DeniedPermanently (Android stops asking once
`ShouldShowRationale` is false; only the system settings can change it), or NotSupported. Denied and DeniedPermanently
show a message with an **Open settings** button (`AppInfo.ShowSettingsUI`). Android manifest: CAMERA,
ACCESS_FINE_LOCATION, ACCESS_COARSE_LOCATION, VIBRATE, storage for Android 9 and older, camera and GPS marked
`required="false"`, and the IMAGE_CAPTURE intent query. Windows: `Package.appxmanifest` declares `webcam` and
`location`; the app runs unpackaged, so Windows applies its own privacy settings.

| UC | Flow | Permission | Windows fallback |
|---|---|---|---|
| UC1 Scan to find | Bottom bar **Scan** → `scanner?purpose=find`. Known shipment → `../shipment-details?trackingNumber=`; unknown → "Create shipment" → `../shipment-edit?newTrackingNumber=`. Torch toggle and manual entry. Any decoded value (also a non-ApexPost QR code) is shown with its format and decode time. | Camera, when the scanner opens | No camera view; "Camera scanning is not available on Windows", manual entry |
| UC2 Counter intake | Details → **Receive at counter** (`intake?trackingNumber=`). Photo with MediaPicker (size and quality from Settings), saved in `AppDataDirectory/intake-photos`, retake deletes the old file, remove; condition; notes (max 200, counter); optional label scan (`scanner?purpose=intake` returns `scanned`); **Mark received here** = one GPS reading with the accuracy and timeout from Settings, showing coordinates, accuracy and time. Saved in `intake-records.json`; the details page shows the latest intake. | Camera on "Take photo"; location on "Mark received here" | "Take photo" opens the Windows camera; a PC without a webcam gets a separate **Choose photo file** button (MediaPicker pick, no camera permission); Windows location if available (coarse, about ±8 km on my lab VM), otherwise a message and the intake is saved without a location |
| UC3 Dispatch bag | `dispatch-bag` → **Scan parcels** (`scanner?purpose=bag`, continuous). `BagService` rejects a wrong format, a duplicate (counted, red flash, long vibration), an unknown shipment (checked with `GET /shipments/{n}`, 404 → counted) and a full bag. Live count `n / limit`. Grouped by city. **Close bag** → `../bag-summary` with the `DispatchBag`. | Camera (scanner) | Manual entry on the bag page and in the scanner |
| UC4 Label | Details → **Label** (`label?trackingNumber=`): white label with tracking number, city, weight, QR code and Code 128 barcode, drawn by ZXing.Net as BMP images (the same code on Android and Windows). Also a QR generator for any text. | none | Works the same on Windows (generate on the laptop, scan with the phone) |
| UC5 CSV import | `csv-import` → FilePicker with a filter per platform (Android MIME types, Windows `.csv`). The device checks columns, tracking number format, weight is a number, required values and duplicates in the file; the grouped preview shows Valid / Invalid with the reason. **Import** sends valid rows one by one with progress (`7 of 12 imported`) and **Cancel**; each row shows Created, 400 (the API's field messages) or 409. Row limit and continue / stop are Settings (D5). | none | Works the same (Windows file picker) |
| UC6 Nearest branch | `branch-finder` reads `branches.json`, gets a location and sorts by `Location.CalculateDistance` (shown through DistanceToTextConverter). Tapping a branch shows its details (address, hours, phone, coordinates, Open in maps). | Location, when the page opens or on "Use my location" | No location → "choose your city": distances are measured from that city's branch |
| UC7 Day report | `day-report`: date picker, count by condition, parcels with photo / location, the list, **Export CSV** with the Toolkit FileSaver (time, tracking number, city, condition, latitude, longitude, accuracy, photo yes/no, label scanned, notes). | none (the system save dialog) | Works the same (Windows save dialog) |

Scan feedback (Part F): the scan frame turns green (accepted) or red (rejected) for 0.9 s and the phone vibrates
(60 ms accepted, 350 ms rejected; `Vibration.IsSupported` is false on Windows). The same value seen again within 2.5 s
is ignored, so holding the camera on one label doesn't add or reject it many times.

Measurement helpers (for D1–D3): the scanner times each decode from the moment the camera starts (or "Scan again"),
the location service times each fix and records the accuracy, and the photo service records each file size with the
size / quality used. All three go to a list in Settings that can be exported as CSV. The app only records the
numbers; the choices are in DECISIONS.md.

## 7. Theme system

- Dictionaries: `Colors.xaml` (fixed brand and scan colours), `LightTheme.xaml` / `DarkTheme.xaml` (same keys),
  `Styles.xaml` (fixed sizes and all styles), merged in `App.xaml`.
- Static vs dynamic: spacing, sizes, thicknesses and the label / QR sizes are `StaticResource` (`SpaceS`, `SpaceM`,
  `ThumbnailSize`, `QrCodeSize`, `ScanFrameSize`, `CardPadding`, ...); every colour that follows the theme is
  `DynamicResource`.
- Global styles: implicit styles for ContentPage, Shell, Label, Entry, Editor, Picker, Button, ProgressBar, Switch,
  DatePicker, ActivityIndicator, RefreshView; explicit styles built with `BasedOn` (`CaptionLabel` → `FieldLabel`,
  `BaseButton` → `SecondaryButton` / `ChipButton` → `ChipSelectedButton`, `BottomBarButton` → `BottomBarScanButton`,
  `BaseLabel` → `ScannerStatusLabel`).
- `AppThemeBinding`: the bars over the camera (`ScannerBarBorder`) and the photo frame (`PhotoFrameBorder`).
- `OnPlatform`: the new `ScannerStatusLabel` style (larger text and padding on Android).
- Light / Dark / System: chosen in Settings and remembered with Preferences (`ThemeManager`). System follows the device
  theme live (`RequestedThemeChanged`). The printable label stays black on white in both themes on purpose, so it can
  be printed and scanned; the camera overlay uses fixed white text on a dark bar.

Handler customisation added this week: `EditorHandler` (the intake notes) – borderless like the entries, and on Android
the text starts at the top-left of the multi-line box.

## 8. API gaps

| Need | What the API offers | What the app does |
|---|---|---|
| Store the intake (photo, condition, location) | no intake endpoint, no file upload | kept on the device (`intake-records.json` and photo files in AppDataDirectory); the details page and the day report read them; old photos are deleted after the kept period |
| Check that a scanned parcel exists | `GET /shipments/{trackingNumber}` (404 when unknown) | one call per scanned parcel in the bag |
| Dispatch bags | no bag or manifest endpoint | the bag lives in memory until it is closed; the summary is not sent anywhere |
| Bulk create | no bulk endpoint | one `POST /shipments` per valid row, in order, with cancellation |
| Branches | no branch endpoint | `Resources/Raw/branches.json` shipped with the app |
| Day report | no intake data on the server | built from the device's intake records |
| Real phone on the development API | the API is http-only on port 5302 for Android | `adb reverse tcp:5302 tcp:5302`; the app uses `http://127.0.0.1:5302/` on a real device and `10.0.2.2` on the emulator |
