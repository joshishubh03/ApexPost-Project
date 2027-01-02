using Android.App;
using Android.Runtime;

namespace ApexPost.Branch;

[Application]
public class MainApplication(IntPtr handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    /// <summary>
    /// Week 10 (OF1): Couchbase Lite 4.x on Android needs Activate(Context) before the first database is opened.
    /// .NET MAUI creates App (and with it the CouchbaseDatabase singleton) inside MauiApplication.OnCreate, which runs
    /// before MainActivity exists, so the activation happens here, before base.OnCreate().
    /// </summary>
    public override void OnCreate()
    {
        Couchbase.Lite.Support.Droid.Activate(this);
        base.OnCreate();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
