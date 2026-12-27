using Microsoft.Maui.Handlers;
#if ANDROID
using Android.Content.Res;
using Microsoft.Maui.Platform;
#endif

namespace ApexPost.Branch.Handlers;

/// <summary>
/// Handler mapper customisations (Week 9 adds the Editor). A MAUI control (Entry) is drawn by its handler (EntryHandler) as a native view
/// (Android AppCompatEditText, WinUI TextBox); a mapper entry runs every time a property is applied, so code added
/// here changes the native view for every control of that type in the app.
/// </summary>
public static class HandlerCustomizations
{
    public static void Apply()
    {
        // 1. Entry: no native underline / border. The app draws its own rounded field (style "FieldBorder").
        EntryHandler.Mapper.AppendToMapping("ApexPostBorderlessEntry", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList = ColorStateList.ValueOf(Colors.Transparent.ToPlatform());
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
        });

        // 2. Picker: the same borderless look, so pickers match the entries in the forms.
        PickerHandler.Mapper.AppendToMapping("ApexPostBorderlessPicker", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList = ColorStateList.ValueOf(Colors.Transparent.ToPlatform());
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
        });

        // 4. Editor (new in Week 9, intake notes): the same borderless look as the entries, and on Android the text
        //    starts at the top instead of being centred vertically in the multi-line box.
        EditorHandler.Mapper.AppendToMapping("ApexPostBorderlessEditor", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList = ColorStateList.ValueOf(Colors.Transparent.ToPlatform());
            handler.PlatformView.Gravity = Android.Views.GravityFlags.Top | Android.Views.GravityFlags.Start;
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
        });

        // 3. Button (ModifyMapping: keep MAUI's own corner-radius mapping, then add to it).
        //    Android: flat buttons without the elevation shadow. Windows: at least 40 px high, an easier target.
        ButtonHandler.Mapper.ModifyMapping(nameof(IButtonStroke.CornerRadius), (handler, view, previous) =>
        {
            previous?.Invoke(handler, view);
#if ANDROID
            handler.PlatformView.StateListAnimator = null;
#elif WINDOWS
            handler.PlatformView.MinHeight = 40;
#endif
        });
    }
}
