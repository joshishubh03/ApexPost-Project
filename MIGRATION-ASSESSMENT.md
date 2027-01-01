# ApexPost Courier: migration assessment (Week 10, Parts D–F)

The legacy app is in `legacy/apexpost-courier-legacy/`, committed unchanged as the trainer provided it (commit
"Week 10: add the legacy ApexPost Courier (Xamarin.Forms 5) from the trainer, unchanged"). It can't be built any more:
Microsoft ended support for all Xamarin SDKs on 1 May 2024, the Xamarin workloads are not in Visual Studio 2026 or the
.NET 10 SDK, and Google Play now requires a newer Android target (API 35/36) than Xamarin.Android can build. So this
assessment was made by reading the code and project files. All counts below were run from the repository root.

## D-1 Inventory

| Project | Target framework | Project format | Contents |
|---|---|---|---|
| `ApexPost.Courier` | `netstandard2.0` | SDK-style (`<Project Sdk="Microsoft.NET.Sdk">`) | App, 2 pages, 3 view models, model, converter, 3 service interfaces, `DeliveryStore`, embedded `Data/deliveries.json` |
| `ApexPost.Courier.Android` | Xamarin.Android `MonoAndroid` v13.0 (`TargetFrameworkVersion v13.0`, `targetSdkVersion 33`) | Old non-SDK format (`ToolsVersion="15.0"`, `ProjectTypeGuids`, explicit `<Compile Include>` list, imports `Xamarin.Android.CSharp.targets`) | `MainActivity` (FormsAppCompatActivity), the 3 Android service implementations, Android resources and manifest |

Solution: `ApexPost.Courier.sln` with the two projects (VS 17 format).

| What | Count | Command |
|---|---|---|
| Pages (XAML `ContentPage`) | 2 (`DeliveriesPage`, `DeliveryDetailsPage`) | `git grep -l "<ContentPage" -- legacy/apexpost-courier-legacy` |
| View models | 3 (`BaseViewModel`, `DeliveriesViewModel`, `DeliveryDetailsViewModel`) | `git ls-files "legacy/apexpost-courier-legacy/*ViewModels/*.cs"` |
| `DependencyService.Get` calls | 3 (1 in `DeliveriesViewModel.cs`, 2 in `DeliveryDetailsViewModel.cs`) | `git grep -c "DependencyService.Get" -- legacy/apexpost-courier-legacy` |
| `[assembly: Dependency]` registrations | 3 (one per Android service) | `git grep -c "assembly: Xamarin.Forms.Dependency" -- legacy/apexpost-courier-legacy` |
| `MessagingCenter` calls | 2 (1 `Subscribe` in `DeliveriesViewModel.cs`, 1 `Send` in `DeliveryDetailsViewModel.cs`) | `git grep -n "MessagingCenter\.\(Subscribe\|Send\)" -- legacy/apexpost-courier-legacy` |
| `using Xamarin.*` lines | 9 in 7 files | `git grep -c "using Xamarin" -- legacy/apexpost-courier-legacy` |
| XAML files on the Xamarin.Forms namespace | 3 | `git grep -l "xamarin.com/schemas/2014/forms" -- legacy/apexpost-courier-legacy` |

## D-2 Dependency audit

| Package | Version | Status in .NET MAUI | Risk | Reason |
|---|---|---|---|---|
| Xamarin.Forms | 5.0.0.2662 | **Replace with** .NET MAUI (`Microsoft.Maui.Controls`, the `$(MauiVersion)` of the installed workload, 10.0.110) | High | Every page, the App class, the Android activity and all XAML namespaces change; several controls used here are obsolete in MAUI (RelativeLayout, Frame, ListView/ViewCell, MessagingCenter). |
| Xamarin.Essentials | 1.8.1 | **Built in** to .NET MAUI (Microsoft.Maui.Essentials: `Connectivity`, `Share`, `FileSystem`, `DeviceInfo`, `MainThread`) | Low | Same APIs under `Microsoft.Maui.*` namespaces; only `using` lines and the `Platform.Init` call in `MainActivity` change. |
| Xamarin.CommunityToolkit | 2.0.6 | **Replace with** CommunityToolkit.Maui 15.0.1 (allowed from Week 9) | Medium | `EventToCommandBehavior` and `InvertedBoolConverter` exist in the MAUI toolkit with a new XAML namespace; `ItemTappedEventArgsConverter` is for ListView and is no longer needed once ListView becomes CollectionView. |
| Newtonsoft.Json | 13.0.3 | **Remove** (it would still work, but System.Text.Json is built into .NET 10) | Low | Used by one model (`[JsonProperty]` ×7, `[JsonIgnore]` ×1) and one `JsonConvert.DeserializeObject` call; System.Text.Json with web defaults reads the same camelCase JSON. |
| Acr.UserDialogs | 7.2.0.564 | **No MAUI version in this project's allowed list** (7.x targets Xamarin only); remove | Medium | Used for the "Loading…" dialog (`ShowLoading`/`HideLoading`) and initialised in `MainActivity`. `RefreshView` already shows a spinner while `IsRefreshing` is true, and short messages use the CommunityToolkit.Maui toast, so no replacement package is needed. |

## D-3 Breaking changes found in this code

| # | Change | File (lines) | .NET MAUI replacement | Upgrade Assistant or me? |
|---|---|---|---|---|
| 1 | `Device.BeginInvokeOnMainThread` | `ViewModels/DeliveriesViewModel.cs` (2) | `MainThread.BeginInvokeOnMainThread`, or not needed where already on the UI thread | Me (obsolete API, CS0618) |
| 2 | `Device.StartTimer` | `ViewModels/DeliveriesViewModel.cs` (1) | `IDispatcher.CreateTimer()` / `IDispatcherTimer` (injected `IDispatcher`) | Me |
| 3 | `Device.RuntimePlatform == Device.iOS` | `Views/DeliveriesPage.xaml.cs` (1) | `DeviceInfo.Current.Platform == DevicePlatform.iOS`; removed, because iOS is not a target and Shell handles the status bar | Me |
| 4 | `Color.FromHex` | `Converters/StatusToColorConverter.cs` (3) | `Color.FromArgb` | Me (obsolete, CS0618) |
| 5 | `RelativeLayout` with `ConstraintExpression` | `Views/DeliveriesPage.xaml` (10) | `Grid` with two columns and two rows | Me (only in the Compatibility namespace in MAUI) |
| 6 | `Frame` | `Views/DeliveriesPage.xaml` (2), `Views/DeliveryDetailsPage.xaml` (2), `App.xaml` style (1) | `Border` with `StrokeShape="RoundRectangle 10"` and `Shadow` | Me (Frame is obsolete in .NET 9+) |
| 7 | `ListView` + `ViewCell`, `IsPullToRefreshEnabled`, `ItemTapped` | `Views/DeliveriesPage.xaml` (3 ListView, 2 ViewCell) | `RefreshView` + `CollectionView` with `SelectionMode="Single"` / `SelectionChangedCommand` | Me |
| 8 | `Application.MainPage` (set) and `Application.Current.MainPage.Navigation` | `App.xaml.cs` (1), `DeliveriesViewModel.cs` (1), `DeliveryDetailsViewModel.cs` (1) | `CreateWindow` returning a `Window` with `AppShell`; navigation through Shell routes (`Shell.Current.GoToAsync`) behind an `INavigationService` | Me |
| 9 | `MessagingCenter.Subscribe/Send` | `DeliveriesViewModel.cs` (1), `DeliveryDetailsViewModel.cs` (1), `Messages.cs` (constant) | `WeakReferenceMessenger` with a `DeliveryCompletedMessage` record; recipient unregisters when done | Me (obsolete in MAUI, CS0618) |
| 10 | `*AndExpand` layout options | `Views/DeliveriesPage.xaml` (4), `Views/DeliveryDetailsPage.xaml` (3) | `Fill`/`Center`/`Start` plus `Grid` rows and columns (StackLayout in MAUI ignores "expand") | Me (obsolete, warnings) |
| 11 | `DependencyService.Get` and `[assembly: Dependency]` | 3 calls in 2 view models, 3 attributes in the Android services | Constructor injection, services registered in `MauiProgram` | Me (Part F) |
| 12 | XAML namespace `http://xamarin.com/schemas/2014/forms` | 3 XAML files | `http://schemas.microsoft.com/dotnet/2021/maui` | Upgrade Assistant |
| 13 | `using Xamarin.Forms;` / `using Xamarin.Forms.Xaml;` / `using Xamarin.Essentials;` | 9 lines in 7 files | `Microsoft.Maui.Controls`, `Microsoft.Maui.Controls.Xaml`, `Microsoft.Maui.*` (mostly implicit usings) | Upgrade Assistant |
| 14 | `FormsAppCompatActivity`, `Forms.Init`, `Xamarin.Essentials.Platform.Init`, `LoadApplication` | `MainActivity.cs` (5) | `MauiAppCompatActivity`, `MainApplication : MauiApplication`, `MauiProgram.CreateMauiApp()` | Upgrade Assistant changes the base class; the rest is me |
| 15 | `xct:` toolkit namespace `http://xamarin.com/schemas/2020/toolkit` | `Views/DeliveriesPage.xaml` (3) | `http://schemas.microsoft.com/dotnet/2022/maui/toolkit` and `UseMauiCommunityToolkit()` | Me |
| 16 | `Acr.UserDialogs` (`UserDialogs.Instance.ShowLoading/HideLoading`, `UserDialogs.Init`) | `DeliveriesViewModel.cs` (3), `MainActivity.cs` (2) | Removed; `RefreshView.IsRefreshing` shows the spinner | Me |
| 17 | Newtonsoft.Json attributes and `JsonConvert` | `Models/Delivery.cs` (8), `Services/DeliveryStore.cs` (1) | System.Text.Json (`JsonSerializer.Deserialize` with web defaults) | Me |

## D-4 Framework mapping

| Xamarin.Forms | .NET MAUI |
|---|---|
| XAML `xmlns="http://xamarin.com/schemas/2014/forms"` | `xmlns="http://schemas.microsoft.com/dotnet/2021/maui"` |
| XAML `xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"` | unchanged |
| `xmlns:xct="http://xamarin.com/schemas/2020/toolkit"` | `xmlns:toolkit="http://schemas.microsoft.com/dotnet/2022/maui/toolkit"` |
| `using Xamarin.Forms;` | `using Microsoft.Maui.Controls;` (implicit using in a MAUI project) |
| `using Xamarin.Forms.Xaml;` | `using Microsoft.Maui.Controls.Xaml;` |
| `using Xamarin.Essentials;` | `Microsoft.Maui.ApplicationModel`, `Microsoft.Maui.Networking`, `Microsoft.Maui.Storage`, `Microsoft.Maui.Devices`, `Microsoft.Maui.ApplicationModel.DataTransfer` |
| `DependencyService.Get<T>()` / `[assembly: Dependency]` | `builder.Services.AddSingleton<IToastService, ToastService>()` in `MauiProgram` and constructor injection |
| `MessagingCenter.Subscribe/Send` | `WeakReferenceMessenger.Default.Register/Send` (CommunityToolkit.Mvvm) |
| `Application.MainPage = new NavigationPage(...)` | `protected override Window CreateWindow(IActivationState?) => new(new AppShell())` |
| `FormsAppCompatActivity` + `LoadApplication(new App())` | `MauiAppCompatActivity` + `MainApplication : MauiApplication` + `MauiProgram.CreateMauiApp()` |
| Three-project structure (shared .NET Standard library, Android head, iOS head; this app has two) | One single MAUI project with `Platforms/Android` and `Platforms/Windows`, resources in `Resources/` (`MauiIcon`, `MauiSplashScreen`, `MauiFont`, `MauiImage`) |

## E-1 Upgrade Assistant run

Branch `week10-ua-automated` (pushed). The legacy solution was copied to `ua/apexpost-courier/` in its own commit,
then the tool ran on the copy and its changes were committed unchanged as one commit:

```
git worktree add E:\Lab_UA -b week10-ua-automated
upgrade-assistant upgrade ua\apexpost-courier\ApexPost.Courier\ApexPost.Courier.csproj --operation Inplace --targetFramework net10.0 --non-interactive
upgrade-assistant upgrade ua\apexpost-courier\ApexPost.Courier.Android\ApexPost.Courier.Android.csproj --operation Inplace --targetFramework net10.0 --non-interactive
```

| Commit on `week10-ua-automated` | What |
|---|---|
| `add2590` | Copy of the legacy solution |
| `5d855f2` | Upgrade Assistant output, unchanged |
| `6c2c97a` | `docs/week10/upgrade-assistant-log.txt` (the tool's console output) |
| `8a8bd84` | `docs/week10/build-automated.txt` |

Upgrade Assistant 1.0.518. Passing the `.sln` was refused ("Project path is invalid"), so it was run once per project.

- **Shared project:** finished (exit code 0).
- **Android project:** stopped before changing anything: `InvalidProjectFileException: The imported project ...\MSBuild\Xamarin\Android\Xamarin.Android.CSharp.targets was not found`. The old-format project imports the Xamarin.Android targets, and these are no longer installed with Visual Studio 2026 or the .NET 10 SDK, so the tool cannot even load it. The full error is in the log.

## E-2 What the Upgrade Assistant changed

`git diff --stat add2590 5d855f2`: 11 files changed, 74 insertions, 39 deletions, all in the shared project. The Android project is unchanged.

| Area | Change |
|---|---|
| **Project format** | Still SDK-style, rewritten: `<TargetFramework>netstandard2.0</TargetFramework>` and `ProduceReferenceAssembly` removed; `UseMaui=True`, `SingleProject=true`, `ImplicitUsings=enable`, `OutputType=Library` added; `SupportedOSPlatformVersion` for android 21, ios 11, maccatalyst 13.1, windows 10.0.19041.0, tizen 6.5 |
| **Target frameworks** | `net10.0-ios;net10.0-android;net10.0`, plus `net10.0-windows10.0.19041.0` on Windows. It stays a library: the result is a multi-project app (shared library + platform head), not a single project |
| **Packages removed** | Xamarin.Forms 5.0.0.2662, Xamarin.Essentials 1.8.1, Xamarin.CommunityToolkit 2.0.6 |
| **Packages added / changed** | CommunityToolkit.Maui 16.0.0 (added); Newtonsoft.Json 13.0.3 → 13.0.4; Acr.UserDialogs 7.2.0.564 **kept** ("Skipped": no mapping). No `Microsoft.Maui.Controls` reference was added, so the build warns MA002 |
| **C# namespaces** | In all 7 C# files: `using Xamarin.Forms;`, `using Xamarin.Forms.Xaml;` and `using Xamarin.Essentials;` replaced with `Microsoft.Maui`, `Microsoft.Maui.Controls`, `Microsoft.Maui.Controls.Xaml`, `Microsoft.Maui.Controls.Compatibility` and `Microsoft.Maui.Networking` |
| **C# code** | `Color.FromHex` → `Color.FromArgb` (3, in the converter). `Device.StartTimer` and `Device.RuntimePlatform` are **not** changed, only marked with `// TODO ... is no longer supported` comments. New file `MauiProgramExtensions.cs` (`UseSharedMauiApp`, with `UseMauiCommunityToolkit` and an `AppShell` registration, although the app has no AppShell) |
| **XAML namespaces** | `http://xamarin.com/schemas/2014/forms` → `http://schemas.microsoft.com/dotnet/2021/maui` in the 3 XAML files; the toolkit namespace → `http://schemas.microsoft.com/dotnet/2022/maui/toolkit` |
| **XAML controls** | `RelativeLayout` and its `ConstraintExpression`s are moved to the `Microsoft.Maui.Controls.Compatibility` namespace (kept, not replaced). Frame, ListView/ViewCell and `*AndExpand` are left as they were |

Not touched at all: `MessagingCenter`, `DependencyService`, `Application.MainPage`, `Device.BeginInvokeOnMainThread`, Acr.UserDialogs calls, and everything in the Android project (MainActivity, the 3 `[assembly: Dependency]` services).

## E-3 What it left for me

`docs/week10/build-automated.txt`:

- **Shared project:** **41 errors, 6 warnings**. The repository's `Directory.Build.props` turns warnings into errors, so obsolete APIs and nullable warnings count as errors here.
- **Android project:** **1 error** (MSB4019: the Xamarin.Android targets are missing).
- The errors are in the `net10.0` target; the platform targets only reach the MA002 warning.

The first 20 errors, grouped by code:

| Code | Count in the first 20 | What it means here |
|---|---|---|
| CS8767 / CS8612 / CS8625 / CS8602 / CS8618 | 11 | Nullable reference types: the upgraded project has `Nullable` on (from `Directory.Build.props`) and the Xamarin code was written without it. The converter's `Convert(object value, ...)` signatures don't match MAUI's `object?` parameters; `BaseViewModel` raises `PropertyChanged` with null; the model's strings have no default |
| CS0618 | 6 | Obsolete APIs the tool did not replace: `ListView` (generated XAML code, 2), `Device.RuntimePlatform`, `Device.iOS`, `Application.MainPage` get and set |
| CS0612 | 2 | The whole `Device` class is obsolete (`Device.RuntimePlatform == Device.iOS` in `DeliveriesPage.xaml.cs`) |
| CS0122 | 1 | `MessagingCenter` is internal in .NET 10 MAUI, so it can't be used at all |

The remaining 21 errors add the same groups:

- `Device.StartTimer` and `Device.BeginInvokeOnMainThread` (CS0618/CS0612);
- the second `MessagingCenter` call (CS0122);
- the stream and return nullability in `DeliveryStore` (CS8604, CS8603);
- `CS1061 UseMauiCommunityToolkit` and `CS0246 AppShell` in the tool's own `MauiProgramExtensions.cs`: it added a call and a type the project doesn't have, because it had no `using CommunityToolkit.Maui` and no shell.

Acr.UserDialogs compiled (it targets .NET Standard) but would fail at run time, because it needs `UserDialogs.Init` with an Android activity, and the Android head could not be converted.

## E-4 Manual conversion and "Automated vs manual"

The hand-made project is `courier-maui/ApexPost.Courier/ApexPost.Courier.csproj` (solution
`courier-maui/ApexPost.Courier.Maui.slnx`; the folder is not called `ApexPost.Courier` at the repository root because
the Week 5 console project already uses that name). The shared code and the Android code were copied in and converted.

| | Upgrade Assistant (`ua/apexpost-courier/ApexPost.Courier/ApexPost.Courier.csproj`) | Manual (`courier-maui/ApexPost.Courier/ApexPost.Courier.csproj`) |
|---|---|---|
| Structure | Still two projects: a MAUI class library plus the old Android project it could not load | One single project with `Platforms/Android` and `Platforms/Windows` |
| Output | `OutputType=Library` | `OutputType=Exe` (it is the app) |
| Target frameworks | `net10.0-ios;net10.0-android;net10.0` (+ windows) | `net10.0-android` (+ `net10.0-windows10.0.19041.0` on Windows); no iOS, because the legacy app had no iOS head and there is no Mac to build it |
| ApplicationId / version | none (lived in the old AndroidManifest: `com.apexpost.courier`, versionCode 12, versionName 1.4.2) | `ApplicationId=com.apexpost.courier` (the same id, so it updates the installed app), `ApplicationDisplayVersion=2.0.0`, `ApplicationVersion=13` |
| Android minimum | 21.0 | 24.0 (the same as the Branch app) |
| Resources | none (icons and splash still in the old Android `Resources/mipmap-*`) | `MauiIcon` (appicon.svg + appiconfg.svg), `MauiSplashScreen`, `MauiFont` (Open Sans), `MauiImage` (parcel.svg) |
| MAUI package | missing (MA002 warning) | `Microsoft.Maui.Controls $(MauiVersion)` |
| Toolkit | CommunityToolkit.Maui 16.0.0 | CommunityToolkit.Maui 15.0.1 (the version allowed since Week 9 and used by the Branch app) and CommunityToolkit.Mvvm 8.4.2 |
| Removed | Xamarin.Forms, Essentials, XCT | Also Acr.UserDialogs and Newtonsoft.Json |
| Build | 41 + 1 errors | **0 errors, 0 warnings** for Android (`docs/week10/build-final.txt`) and 0/0 for Windows |

**I continued with the manual project.**

- The automated result kept the multi-project structure, and its Android half could not be converted on this machine at all.
- It kept Acr.UserDialogs and RelativeLayout (through the Compatibility namespace), so most of its changes would be undone anyway.
- The single project is the structure .NET MAUI recommends, and it is the same shape as the Branch app, so both apps build and run the same way.

## E-5 Namespaces and old APIs

| Legacy | Now (in `courier-maui`) |
|---|---|
| `http://xamarin.com/schemas/2014/forms` | `http://schemas.microsoft.com/dotnet/2021/maui` in every MAUI XAML file (App, AppShell, the 2 pages, `Resources/Styles/Styles.xaml`). `Platforms/Windows/App.xaml` is the WinUI host file of every MAUI app and uses the WinUI namespace |
| `Frame` | `Border` with `RoundRectangle` and `Shadow` (styles `Card` and `Badge`) |
| `RelativeLayout` | `Grid` (header: 2 columns × 2 rows) |
| `ListView` + `ViewCell`, pull to refresh | `RefreshView` + `CollectionView` |
| `Device.StartTimer` | `IDispatcherTimer` (from the page's `IDispatcher`) |
| `Device.BeginInvokeOnMainThread` | `MainThread.BeginInvokeOnMainThread` where an event can arrive on a background thread (connectivity change, toast); the dispatcher timer already ticks on the UI thread |
| `Device.RuntimePlatform` (the iOS padding check) | Removed (Shell handles the safe area); the device text comes from `IDeviceInfo` plus a per-platform partial member |
| `Color.FromHex` | `Color.FromArgb` |
| `Application.MainPage` | `App.CreateWindow` returning `new Window(shell)` |
| `*AndExpand` | Grid rows/columns and `Fill`/`Center` |

Result of the check for leftover Xamarin names, run on the week10 branch:

```
> git grep -n "Xamarin\." -- "*.cs" "*.xaml" "*.csproj" ":!legacy"
(no output)
```

The only matches outside `legacy/` are in documentation and in the two saved logs under `docs/week10/`, which quote
the old names on purpose.

## F-1 DependencyService removed

```
> git grep -n -e "DependencyService" -e "assembly: Dependency" -e "assembly: Xamarin.Forms.Dependency" -- courier-maui
(no output)
```

## F-2 to F-4 (summary; details in WEEK10-DESIGN.md)

- **Platform services.** `IToastService`, `IDeviceInfoService` and `IFileShareService` are kept, each implemented by a partial class:
  - the shared part is in `Services/`, the platform part in `Platforms/Android/Services` and `Platforms/Windows/Services`;
  - the toast uses the CommunityToolkit.Maui `Toast`, the file share uses the .NET MAUI `Share` API, and device info wraps `IDeviceInfo`.
- **Registration.** All registrations are in `MauiProgram`. Pages and view models arrive through constructors (Shell creates the pages, which are registered in DI).
- **Messaging.** `MessagingCenter` is replaced by `WeakReferenceMessenger`. `DeliveriesViewModel` registers in its constructor and unregisters in `Dispose`, which the page calls when its handler is removed.
