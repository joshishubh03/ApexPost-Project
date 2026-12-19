# MVVM commands: ICommand and RelayCommand (courier app)

Lab: *ICommand & RelayCommand in .NET MAUI*, Stage 1 and Stage 2. The lab is applied to the existing courier app
(`ApexPost.Courier`) instead of a separate StudentHub project. The lab's `Student` (Name, Course) becomes a
`DeliveryStop` (TrackingNumber, City): one parcel on the courier's run sheet for the day.

Goal: button actions run through `ICommand` on a ViewModel, with **no `Button.Clicked` handlers** in page
code-behind. The code-behind of both new pages only calls `InitializeComponent()` and sets `BindingContext`.

## ICommand in one table

| Member | Purpose | In this app |
|---|---|---|
| `Execute(parameter)` | Runs the action | Add a stop, delete a stop, ... |
| `CanExecute(parameter)` | Is the action allowed right now? MAUI disables the button when it returns `false` | Add is disabled until both fields have text |
| `CanExecuteChanged` | Tells the button to call `CanExecute` again | Raised from the property setters |

## Files

| File | Stage | What it does |
|---|---|---|
| `ApexPost.Courier/Models/DeliveryStop.cs` | 1, 2 | The model: `Id`, `TrackingNumber`, `City` |
| `ApexPost.Courier/ViewModels/RunSheetCommandViewModel.cs` | 1 | `AddStopCommand` built with MAUI's `Command`, exposed as `ICommand` |
| `ApexPost.Courier/Pages/RunSheetCommandPage.xaml` (+ `.xaml.cs`) | 1 | Tab **ICommand Lab** |
| `ApexPost.Courier/Commands/RelayCommand.cs` | 2 | Reusable `ICommand`: forwards `Execute` / `CanExecute` to delegates |
| `ApexPost.Courier/ViewModels/RunSheetRelayCommandViewModel.cs` | 2 | Seven `RelayCommand`s: save, delete, edit, clear, confirm / cancel delete, clear all |
| `ApexPost.Courier/Pages/RunSheetRelayCommandPage.xaml` (+ `.xaml.cs`) | 2 | Tab **RelayCommand Lab** |
| `ApexPost.Courier/ViewModels/OfflineBannerViewModel.cs` | Exercise 5 | `RelayCommand` reused in a ViewModel of the existing app |
| `ApexPost.Courier/Pages/OfflineBanner.cs` | Exercise 5 | The red offline banner now binds to that ViewModel and has a Dismiss button |
| `ApexPost.Courier/ViewModels/ThemeViewModel.cs`, `Services/ThemeService.cs` | Theme | System / Light / Dark switch: one `RelayCommand`, the theme name as `CommandParameter` |
| `ApexPost.Courier/Controls/ThemePicker.xaml` (+ `.xaml.cs`) | Theme | The switch shown at the top of both lab pages |
| `ApexPost.Courier/Styles/LabStyles.xaml` (+ `.xaml.cs`) | Theme | Light and dark colours for the lab pages (`AppThemeBinding`) |
| `ApexPost.Courier/App.cs`, `MauiProgram.cs` | 1, 2 | Two new tabs in the shell; pages and ViewModels registered in DI; the saved theme applied at start-up |

### Differences from the lab text, and why

| Lab | Here | Why |
|---|---|---|
| `new StudentCommandViewModel()` in the code-behind | The ViewModel arrives through the page constructor (DI) | The app already creates every page through `MauiProgram` |
| `AppShell.xaml` with `FlyoutItem` | Two `Tab`s added in `App.cs` | The courier app's shell is a `TabBar` written in C# |
| No `x:DataType` | `x:DataType` on the page, the `DataTemplate` and the RelativeSource bindings | Compiled bindings: a typo in a binding path is a build error, not a silent runtime failure |
| `RelativeSource AncestorType={x:Type ContentPage}`, `Path=BindingContext.DeleteStudentCommand` | `RelativeSource AncestorType={x:Type vm:RunSheetRelayCommandViewModel}`, `Path=DeleteStopCommand` | Same idea (leave the item's context, reach the page's ViewModel), and it can be compiled |
| The extracted lab code has the setter bodies outside their braces (PDF conversion) | Correct setters | The code as printed does not build |

## Stage 1: MAUI `Command`

`AddStopCommand = new Command(execute: AddStop, canExecute: CanAddStop)`. Both setters call
`((Command)AddStopCommand).ChangeCanExecute()`, which raises `CanExecuteChanged`, so the Add button is enabled
exactly when both `TrackingNumber` and `City` contain non-whitespace text. After a stop is added the inputs are
cleared, which disables the button again. `Stops` is an `ObservableCollection`, so the `CollectionView` updates by
itself.

## Stage 2: reusable `RelayCommand`

`RelayCommand` stores an `Action<object?>` (what to do) and an optional `Predicate<object?>` (whether it is
allowed); `NotifyCanExecuteChanged()` raises `CanExecuteChanged`. The same class is used for every action.

**Passing the row's stop.** Inside the `DataTemplate` the BindingContext is one `DeliveryStop`, not the page's
ViewModel. So the Delete and Edit buttons find the ViewModel with `RelativeSource`, and
`CommandParameter="{Binding .}"` passes the stop of that row. `DeleteStopCommand`'s `CanExecute` checks
`item is DeliveryStop` before anything runs.

## Exercises

| # | Exercise | How |
|---|---|---|
| 1 | Clear command | `ClearCommand` clears both inputs and cancels an edit. It **does** have a `CanExecute`: enabled only when there is something to clear (text in a field, or an edit in progress) |
| 2 | Edit student | `EditStopCommand` receives the row's stop through `CommandParameter` and fills the form; the button text changes to "Save changes" and saving replaces the item in place (`Stops[index] = ...`, a Replace notification) |
| 3 | Delete confirmation | Delete only marks the stop; a confirmation panel ("Remove APX-... from the run sheet?") with **Yes, remove** / **Keep it** comes from the ViewModel (`ConfirmDeleteCommand`, `CancelDeleteCommand`). No prompt inside `RelayCommand`, and no `DisplayAlert` (which is async and would need an async command) |
| 4 | Collection-aware command | `ClearAllStopsCommand` is enabled only while `Stops.Count > 0`; `Stops.CollectionChanged` calls `NotifyCanExecuteChanged()` |
| 5 | Reuse RelayCommand | `OfflineBannerViewModel` (used by the existing offline banner on the New Scan, Pending and Sync tabs) uses the same `RelayCommand` for its new Dismiss button. A new problem shows the banner again |

## Light and dark theme

Both lab pages have a **System / Light / Dark** switch at the top. It is MVVM too:

- `ThemeViewModel.SetThemeCommand` is one `RelayCommand` for all three buttons; each button sends its theme name
  as `CommandParameter` (`"System"`, `"Light"`, `"Dark"`).
- `CanExecute` is `false` for the theme already in use, so that button is shown disabled: the disabled button marks
  the current choice.
- The ViewModel talks to an `IThemeService`, not to `Application.Current`; `MauiThemeService` sets
  `Application.UserAppTheme` and remembers the choice in `Preferences`, so it is applied again at the next start.
- Every colour on the lab pages has a light and a dark value (`AppThemeBinding` in `Styles/LabStyles.xaml`).
  "System" follows the Windows / Android setting.
- The other tabs (Login, New Scan, Pending, Sync) use the platform's default colours, so they follow the theme too.

## How to run

```powershell
dotnet build ApexPost.Courier -f net10.0-windows10.0.19041.0 -t:Run     # Windows (needs the MAUI workload)
```

Or in Visual Studio: startup project **ApexPost.Courier**, target **Windows Machine**, F5. The two lab tabs work
without the API.

## Test

**Stage 1 (tab ICommand Lab)**
1. The row `APX-10000001 / Pune` is there.
2. Leave either field empty: **Add stop** is disabled.
3. Fill both: **Add stop** is enabled.
4. Tap it: a new row appears and both fields clear (the button is disabled again).

**Stage 2 (tab RelayCommand Lab)**
1. Add several stops; each one appears and the heading counts them ("Stops (3)").
2. With an empty field, **Add stop** is disabled.
3. **Delete** on a row shows the confirmation; **Keep it** changes nothing; **Yes, remove** removes only that row.
4. Delete the last stop: "No stops yet." appears and **Clear all** is disabled.
5. **Edit** on a row fills the form ("Edit stop APX-..."); change the city, **Save changes**: the row updates in place.
6. **Clear** is disabled on an empty form and cancels an edit.

**Theme** — tap Dark: the page turns dark and the Dark button is disabled; tap Light, then System. Close and reopen
the app: the last choice is still applied.

**Exercise 5** — stop the API (or switch off the network) and open New Scan: the red banner appears; **Dismiss**
hides it; it comes back when the state changes again.

## Screenshots (`docs/mvvm-commands/`)

As asked: one Windows screenshot in the light theme, the other Windows screenshots in the dark theme, and one on
Android.

| File | Platform / theme | Shows |
|---|---|---|
| `windows-light-stage2-list.png` | Windows, Light | RelayCommand Lab: several stops with Edit and Delete, theme switch at the top |
| `windows-dark-stage1-add-disabled.png` | Windows, Dark | ICommand Lab: one field empty, Add stop disabled |
| `windows-dark-stage1-added.png` | Windows, Dark | ICommand Lab: a new stop added, fields cleared |
| `windows-dark-stage2-delete-confirm.png` | Windows, Dark | The delete confirmation panel |
| `windows-dark-stage2-edit.png` | Windows, Dark | Edit mode: "Edit stop APX-...", Save changes |
| `windows-dark-stage2-empty.png` | Windows, Dark | After Clear all: "No stops yet.", Add stop, Clear and Clear all disabled |
| `android-stage2-list.png` | Android emulator, Dark | RelayCommand Lab on Android |

No screenshot of the offline banner (exercise 5): the app runs in a virtual machine whose network cannot be
switched off without losing the connection to it. The behaviour is described in the test steps above.

## Completion checklist

- [x] Execute, CanExecute and CanExecuteChanged explained (table above)
- [x] `Button.Command` bound to a ViewModel command, no Clicked handlers in the new pages
- [x] `CanExecute` controls whether the buttons are enabled
- [x] Stage 1 with MAUI `Command`
- [x] Reusable `RelayCommand`
- [x] The row's `DeliveryStop` passed through `CommandParameter`
- [x] DataTemplate BindingContext handled with `RelativeSource`
- [x] Add and Delete tested (steps above), plus the five exercises

## Notes

These commands are synchronous on purpose, as in the lab. The existing courier pages (Login, New Scan, Pending,
Sync) do async work (SecureStorage, Couchbase, HTTP), so moving them to commands needs an async command with
running-state handling, which is the next lab (AsyncCommand). Later, CommunityToolkit.Mvvm provides
production-ready `RelayCommand` and `AsyncRelayCommand`.
