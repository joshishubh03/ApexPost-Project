# ApexPost Branch App: design (Weeks 7–8)

`ApexPost.Branch` is a .NET MAUI app for branch staff on Android and Windows. Staff sign in with their ApexPost
account, see the day's dashboard, browse and search shipments, open a shipment and its scan history, and create,
edit or delete shipments. Every screen works on the live ApexPost API (v2). The app holds no data of its own and adds
no business rules: the API decides validation, roles and allowed status changes, and the app shows the result.

## 1. Project structure

One MAUI project in the existing solution (`ApexPost.slnx`, folder `/Branch/`), targeting .NET 10 with
`net10.0-android` and `net10.0-windows10.0.19041.0`. Its only back-end reference is `ApexPost.Client` (the Week 4
typed client).

```
ApexPost.Branch/
├── App.xaml(.cs)            creates the services once; window root = sign-in page or AppShell
├── AppShell.xaml(.cs)       Shell flyout: Dashboard, Shipments, New Shipment, Settings
├── MauiProgram.cs           fonts, handler customisations, XamlCompilation
├── Config/ApiConfig.cs      API base address per platform (#if ANDROID / WINDOWS)
├── Models/                  Shipment, ScanEntry, ShipmentPage, ShipmentDraft, DashboardStats, ...
├── Services/                IShipmentDataService + InMemory / Api implementations, AppSession, ThemeManager
├── Mvvm/                    ObservableObject, RelayCommand, AsyncRelayCommand, ViewModelBase (own code)
├── ViewModels/              one ViewModel per screen (+ ShellViewModel, StatusChip)
├── Views/                   XAML pages; Views/Details = the two content-switching ContentViews
├── Controls/                StatusBadge, StatCard, MessageBanner, BottomBar (reusable ContentViews)
├── Converters/              StatusToColor, StatusToText, HasText, InvertedBool
├── Extensions/              ApiAddressExtension (custom markup extension)
├── Handlers/                HandlerCustomizations (mapper code, platform parts under #if)
├── Resources/               shared by every platform
│   ├── AppIcon/ Splash/     one SVG each; the build makes every platform's icon and splash sizes
│   ├── Images/              apexpost_logo.svg → apexpost_logo.png
│   ├── Fonts/               Open Sans Regular / Semibold
│   └── Styles/              Colors, LightTheme, DarkTheme, Styles
└── Platforms/               platform-only code
    ├── Android/             MainActivity, MainApplication, AndroidManifest, Resources/xml/network_security_config.xml
    └── Windows/             App.xaml (WinUI entry point), app.manifest
```

**Single project, shared resources.** Icons, splash screen, images and fonts are declared once (`MauiIcon`,
`MauiSplashScreen`, `MauiImage`, `MauiFont` in the csproj) and turned into each platform's format at build time.
`Platforms/` holds only what one platform needs: the Android activity and network policy, the WinUI entry point.

**Multi-target platform abstraction.** `ApiConfig.BaseAddress` is one property with two implementations chosen at
compile time:

```csharp
#if ANDROID
    public static Uri BaseAddress { get; } = new("http://10.0.2.2:5302/");   // the PC, seen from the emulator
#elif WINDOWS
    public static Uri BaseAddress { get; } = new("https://localhost:7301/"); // the API's https launch profile
#endif
```

The same idea is used for the handler customisations (section 5) and the Android-only network security config.

## 2. How a control reaches the screen (handlers)

A MAUI control such as `Entry` is a cross-platform description: properties like `Text`, `TextColor` and `Placeholder`,
nothing that can be drawn. When the page is shown, MAUI creates a **handler** for each control (`EntryHandler`). The
handler creates the **native view** and keeps it in step with the control:

```
Entry (MAUI, shared code) ──▶ EntryHandler ──▶ Android: AppCompatEditText   (Android.Widget)
                                         └──▶ Windows: TextBox             (Microsoft.UI.Xaml.Controls)
```

Each handler has a **property mapper**: a table from property name to a method that copies the value to the native
view (`Text` → `MapText`, which sets `EditText.Text` / `TextBox.Text`). When a property changes, the handler looks it
up in the mapper and runs that method. `AppendToMapping` adds a step after MAUI's own, `ModifyMapping` replaces a step
(and can still call the original), so app code can change native views for every control of a type without
subclassing anything.

## 3. XAML decisions

- **Hierarchy.** Every screen is XAML with the shape page → layout → controls. `x:Class` ties each XAML file to its
  partial class, `x:Name` gives code-behind a field (`SectionHost`, `ShipmentList`, `ThemeSwitch`), and the XML
  namespaces `controls:`, `ext:`, `config:`, `styles:` and `converters:` map to `clr-namespace:` imports.
- **Property-element syntax** where a value is an object rather than a string: `Application.Resources`,
  `Border.StrokeShape`, `CollectionView.EmptyView` / `ItemTemplate`, `Label.FormattedText`, `Button.Triggers`,
  `Shell.FlyoutHeader`, and the `VisualStateManager.VisualStateGroups` setter in the button style.
- **Attached properties**: `Grid.Row` / `Grid.Column` / `Grid.ColumnSpan`, `AbsoluteLayout.LayoutBounds` /
  `LayoutFlags`, `BindableLayout.ItemsSource` / `ItemTemplate`, `SemanticProperties.Description`.
- **XAML compilation (XamlC)** is on for the whole assembly (`[assembly: XamlCompilation(XamlCompilationOptions.Compile)]`
  in `MauiProgram.cs`). The XAML is turned into IL at build time instead of being parsed when a page opens. Benefits:
  errors in XAML (unknown types or properties, wrong values, missing `x:Class`) fail the build instead of crashing at
  run time; pages open faster (no XML parsing on the device); and the app is smaller because the XAML text does not
  need to be shipped. Compiled *bindings* (`x:DataType`) are out of scope for this assignment and not used.

### Resources and styles

`Resources/Styles` holds four resource dictionaries, merged in `App.xaml`:

| File | Contents | Used with |
|---|---|---|
| `Colors.xaml` | Brand and statistic colours (same in both themes) | `{StaticResource}` |
| `LightTheme.xaml` / `DarkTheme.xaml` | The same 22 keys (page, card, text, accent, chip, error, ...) with light or dark values | `{DynamicResource}` |
| `Styles.xaml` | Implicit styles (`ContentPage`, `Shell`, `Label`, `Entry`, `Picker`, `Button`, ...) and explicit ones (`PageTitleLabel`, `CardBorder`, `SecondaryButton`, ...) | implicit, or `Style="{StaticResource ...}"` |

**BasedOn**: `Label` and `PageTitleLabel`, `SectionLabel`, `CaptionLabel` are built on `BaseLabel`; every button style
is built on `BaseButton` (`SecondaryButton`, `DangerButton`, `ChipButton` → `ChipSelectedButton`, `BottomBarButton` →
`BottomBarActiveButton`, `FabButton`), so the disabled state, font and corner radius are defined once.

**Light and dark themes at run time.** Every colour in a style or page that should follow the theme is a
`{DynamicResource}`. `ThemeManager` removes the current theme dictionary from `Application.Resources.MergedDictionaries`
and adds the other one; every `DynamicResource` reference updates straight away, on every open page. It also sets
`Application.UserAppTheme`, so native parts (keyboard, system dialogs, scroll bars) follow. Settings offers System,
Light and Dark; the choice is kept in `Preferences`, and "System" follows the device setting when it changes.

### Markup extensions

| Extension | Where | What for |
|---|---|---|
| `{StaticResource}` | styles, converters, brand colours (`StatToday`, `Brand`) | values that never change |
| `{DynamicResource}` | every theme colour in `Styles.xaml` and the pages | colours that change with the theme |
| `{Binding}` + converter | `StatusBadge` colour (`StatusToColorConverter`), status Picker (`StatusToTextConverter`), field error labels (`HasTextConverter`) | turn a value into a colour, text or visibility |
| `{Binding}` + `StringFormat` | `'{0:0.00} kg'` (list, details), `'Updated {0:t}'`, `'Signed in as {0}'`, `'{0:g}'` dates | format numbers and dates |
| `{Binding ..., TargetNullValue=...}` | "No scans yet" | text for a missing value |
| `{x:Static}` | `config:ApiConfig.PlatformName` on the sign-in page | a constant from code |
| `{x:Reference}` | chip and list commands (`Source={x:Reference ShipmentsRoot}`) | bind to another element |
| `{OnPlatform}` | padding, font sizes, button corner radius, badge padding, card corner radius | platform styling |
| `{OnIdiom}` | dashboard grid positions, form layout (one / two columns), flyout behaviour, page padding | phone vs desktop |
| `{ext:ApiAddress}` (own) | sign-in page, Settings, flyout footer (`Prefix='API: '`) | the API address of this platform |

`ApiAddressExtension` implements `IMarkupExtension<string>`; XAML calls `ProvideValue` once when the page is built.

## 4. Layouts per screen

| Screen | Layouts | Why |
|---|---|---|
| Sign-in | ScrollView → VerticalStackLayout | A short form read from top to bottom; ScrollView so the keyboard never hides the button on a phone |
| Dashboard | AbsoluteLayout (root), Grid (stat cards), FlexLayout (quick actions) | AbsoluteLayout lets the bottom bar float over the content. Grid places the cards in rows and columns: 2 × 2 on a phone, 4 in a row on a desktop (OnIdiom). FlexLayout wraps the action buttons when the screen is narrow |
| Shipments list | AbsoluteLayout (root), Grid (page rows), FlexLayout (status chips) | Grid gives the search row, chips, list and paging their own rows, with the list taking the rest (`*`). The chips wrap with FlexLayout. AbsoluteLayout puts the round "New shipment" button and the bottom bar over the list. No ScrollView: the CollectionView scrolls by itself |
| Shipment details | Grid (header / tabs / content host), HorizontalStackLayout (tab buttons), Grid inside ScrollView (Overview) | Grid keeps the header fixed and gives the content host the remaining space. The Overview is a label / value table, which is what a Grid is for; it scrolls on a small phone. The scan history is a CollectionView, not wrapped in a ScrollView |
| Create / edit | ScrollView → VerticalStackLayout → Grid (form), FlexLayout (button row) | The form is long, so it scrolls. The Grid lines labels and fields up in two columns on a desktop and stacks them on a phone (OnIdiom). The buttons wrap on a narrow screen |
| Settings | AbsoluteLayout (root), ScrollView → VerticalStackLayout (cards), Grid (server details) | Cards read top to bottom; the server details are a small label / value table; the bottom bar floats |

**Phone and desktop.** OnIdiom changes the number of columns (dashboard, forms, label widths), the page padding
(`PageContent` style), the maximum form width on a desktop, and the flyout (opens from a button on a phone, always
visible on a desktop).

## 5. Controls and customisation

**Screens and controls**: Entry (sign-in with `IsPassword`, `Keyboard`, `ReturnType` / `ReturnCommand`; search;
form fields with `Keyboard="Numeric"` and `"Telephone"`), Button (disabled through `CanExecute`), CollectionView (list
with ItemTemplate, EmptyView, status badge; scan history), Picker (branch city; status, with a converter for the
display text), RefreshView (pull to refresh), ActivityIndicator (IsBusy).

**Handler customisations** (`Handlers/HandlerCustomizations.cs`, platform code under `#if`):

| # | Mapper | Android | Windows |
|---|---|---|---|
| 1 | `EntryHandler.Mapper.AppendToMapping` | Removes the Material underline (`BackgroundTintList` = transparent) | Removes the TextBox border (`BorderThickness` = 0) |
| 2 | `PickerHandler.Mapper.AppendToMapping` | Same for the Picker's underline | Same for the ComboBox border |
| 3 | `ButtonHandler.Mapper.ModifyMapping("CornerRadius")` (runs MAUI's mapping first) | Flat buttons: no elevation shadow (`StateListAnimator` = null) | Minimum height 40 for an easier target |

The app draws its own rounded field around entries and pickers (style `FieldBorder`), so both platforms look alike.

**Platform-specific styling** (OnPlatform): buttons are pill-shaped on Android (corner radius 22) and Fluent-style on
Windows (6); body text is 15 on Android and 14 on Windows, titles 24 and 28; page and card padding differ; the status
badge has slightly more padding on Android.

**Reusable controls** (ContentViews with BindableProperties): `StatusBadge` (`Status`), `StatCard` (`Title`, `Value`,
`AccentColor`), `MessageBanner` (`Message`, `ShowRetry`, `RetryCommand`), `BottomBar` (`ActiveRoute`).

## 6. MVVM structure

```
View (XAML)  ──binding / commands──▶  ViewModel  ──async calls──▶  IShipmentDataService
                                                                   ├─ InMemoryShipmentDataService (Week 7)
                                                                   └─ ApiShipmentDataService (Week 8)
                                                                        └─▶ ApexPostApiClient (Week 4 typed client)
                                                                              └─HTTPS + Bearer JWT─▶ ApexPost.Api v2
```

- **Views** are XAML. Code-behind only calls `InitializeComponent`, sets the `BindingContext`, and (details page) puts
  the selected ContentView into the content host, which is purely visual.
- **ViewModels** hold the state and behaviour, one per screen: `SignInViewModel`, `DashboardViewModel`,
  `ShipmentsViewModel`, `ShipmentDetailsViewModel`, `ShipmentEditViewModel` (create and edit), `SettingsViewModel`,
  plus `ShellViewModel` for the flyout header and footer.
- **Models** are plain data (`Shipment`, `ScanEntry`, ...). Only ViewModels use `IShipmentDataService`.
- **No DI container.** `App` creates the data service, `AppSession` and `ThemeManager` once (`AppServices`) and passes
  them to ViewModels through their constructors. Switching data source is the one line in `App.xaml.cs`.
- **Own MVVM code, no NuGet library**: `ObservableObject` (`SetProperty`, `[CallerMemberName]`), `RelayCommand` and
  `AsyncRelayCommand` (both with `CanExecute`, `CanExecuteChanged` and `NotifyCanExecuteChanged()`), `ViewModelBase`.
- **AsyncRelayCommand** runs sign-in, load, refresh, save and delete. While it runs, `CanExecute` is false, so a double
  tap cannot create two shipments, and bound buttons show as disabled. `ViewModelBase.RunAsync` sets `IsBusy`, turns
  every `DataServiceException` into a message on the screen, and on a 401 ends the session. Nothing crashes the app.
- **Validation.** Sign-in and Save use `CanExecute` for the simple rule "required fields are filled". The API is the
  final judge: its 400 field errors are shown in the error label under the matching field.
- **Lists** use `ObservableCollection`. Item taps go through `SelectionChangedCommand` (list) and
  `Command` + `CommandParameter` (status chips, bottom bar, Overview / Scan history), never through code-behind events.
- **Binding modes**: `TwoWay` for inputs (Entry text, Picker selection, `SelectedItem`, `IsRefreshing`); the default
  one-way for everything that only displays; `Mode=OneWay` set explicitly where a two-way default would push a value
  back (the dashboard RefreshView).

## 7. Navigation map

```
SignInPage ──(sign-in succeeds: Window.Page = AppShell)──▶ AppShell
     ▲                                                     │
     └──(Sign out, or any 401: Window.Page = SignInPage)───┘

AppShell flyout (FlyoutItem routes)          absolute navigation: Shell.Current.GoToAsync("//shipments")
  //dashboard    DashboardPage   ─┐
  //shipments    ShipmentsPage    ├─ custom floating BottomBar (Dashboard, Shipments, Settings)
  //settings     SettingsPage    ─┘
  //newshipment  ShipmentEditPage (create)

Stack navigation (Navigation.PushAsync, data through the page constructor):
  ShipmentsPage ──push(new ShipmentDetailsPage(new ShipmentDetailsViewModel(services, shipment)))──▶ ShipmentDetailsPage
  ShipmentDetailsPage ──push(new ShipmentEditPage(new ShipmentEditViewModel(services, shipment)))──▶ ShipmentEditPage
  ShipmentEditPage ──save / delete succeeds: PopToRootAsync──▶ ShipmentsPage (reloads from the API)

Content switching (details page): "Overview | Scan history" buttons swap two ContentViews in a content host.
```

| Screen | Flyout | Stack | Content switching | Bottom bar |
|---|---|---|---|---|
| Sign-in | – (window root before the Shell) | – | – | – |
| Dashboard | ✓ `//dashboard` | – | – | ✓ (active) |
| Shipments | ✓ `//shipments` | root of the stack | – | ✓ (active) |
| Shipment details | – | pushed from Shipments | ✓ Overview / Scan history | – |
| Edit shipment | – | pushed from details | – | – |
| New shipment | ✓ `//newshipment` | – | – | – |
| Settings | ✓ `//settings` | – | – | ✓ (active) |

The Shell is never inside a NavigationPage. The bottom bar's `ActiveRoute` highlights the current page, and tapping
the active button does nothing.

## 8. Screens and API endpoints

| Screen | Calls (through `ApiShipmentDataService`) | Errors handled |
|---|---|---|
| Sign-in | `POST /api/auth/token` | 400, 401 "The user name or password is incorrect.", 429 "Too many attempts", network |
| Dashboard | `GET /api/v2/shipments?status=InTransit|Delivered|Failed&pageSize=1` (TotalCount) and `GET /api/v2/shipments?page=n&pageSize=50` (created today) | 401, network + Retry |
| Shipments list | `GET /api/v2/shipments?page=&pageSize=20&status=&city=`; a full tracking number in the search box: `GET /api/v2/shipments/{trackingNumber}` | empty result, 401, 404, network + Retry |
| Shipment details | `GET /api/v2/shipments/{trackingNumber}` and `GET /api/v2/shipments/{trackingNumber}/scans` | 404 "Shipment not found", 401, network |
| Create shipment | `POST /api/v2/shipments` | 400 next to the fields, 409 duplicate tracking number, 403, 401 |
| Edit shipment | `PUT /api/v2/shipments/{trackingNumber}`, then `PATCH .../status` if the status changed | 400, 403 (status needs the Courier role), 404, 409 (Delivered / Failed, or a status change that is not allowed) |
| Delete | `DELETE /api/v2/shipments/{trackingNumber}` after a confirmation dialog | 403, 404, 409 (only Created shipments can be deleted) |
| Settings / Sign out | none: the in-memory token is dropped | returns to sign-in |

| Response | What the app shows |
|---|---|
| 400 | The API's message under each field (`errors` keys mapped to fields: `weightKg` → weight, `$.weightKg` too) |
| 401 | Back to sign-in with "Session expired. Please sign in again." (any screen) |
| 403 | "You don't have permission to do this." |
| 404 | "Shipment not found." |
| 409 | The `detail` (or `title`) of the API's ProblemDetails |
| 429 | "Too many attempts. Wait a minute and try again." |
| Network failure / timeout (15 s) | "Can't reach the server. Check that the ApexPost API is running, then retry." with a Retry button |

## 9. What the app could not do because the API does not support it

No API change was made; these are recorded instead of worked around:

1. **Sign-in is not in the typed client.** `POST /api/auth/token` was kept out of the OpenAPI contract in Week 6
   (`ExcludeFromDescription`), so NSwag did not generate it. It is the one call made with the `HttpClient` directly,
   inside `ApiShipmentDataService`; every other call uses `ApexPostApiClient`.
2. **No free-text search.** The list endpoint filters by exact status and exact city only. The search box therefore
   takes a full tracking number (opens that shipment) or a city name.
3. **No "created today" filter or summary endpoint.** "Created today" is counted from the newest-first list (pages of
   50 until an older shipment appears); the other cards use `TotalCount` of a status filter with `pageSize=1`.
4. **No branch field.** Shipments have a destination city, not a branch. The "branch" Picker offers the branch cities
   and fills the API's `city` field.
5. **Status changes need the Courier role** (`PATCH .../status`), while create, edit and delete need Admin. Branch
   staff signed in as Admin get a 403 when they change a status; the app shows "You don't have permission" and a note
   under the Status field. This is the 403 case in the screenshots.
6. **No http launch profile and an unconditional HTTPS redirect.** The Android emulator cannot use HTTPS with the
   development certificate, and `UseHttpsRedirection` sends plain-HTTP calls to HTTPS. Without changing the API, a
   second instance is started http-only on port 5302 for the emulator (README). Kestrel then has no HTTPS address to
   redirect to.

## 10. AI usage note

I used Claude (Anthropic) as an assistant for this assignment: to help draft the C# and XAML, the PowerShell scripts
and this document, and to explain build errors. I reviewed every file before adding it, made the changes needed to
build and run on my machine, ran the app on Windows and on the Android emulator against my own API, checked every flow
and error case listed above, and took the screenshots.
