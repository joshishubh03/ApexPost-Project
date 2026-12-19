using Android.App;
using Android.Runtime;

namespace ApexPost.Courier;

[Application]
public class MainApplication(IntPtr handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    protected override MauiApp CreateMauiApp()
    {
        // Couchbase Lite needs the Android context before the first database is opened (CourierDatabase).
        Couchbase.Lite.Support.Droid.Activate(this);
        return MauiProgram.CreateMauiApp();
    }
}
