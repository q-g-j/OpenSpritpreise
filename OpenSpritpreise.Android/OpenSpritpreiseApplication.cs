using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;

namespace OpenSpritpreise.Android;

// Avalonia 12 discovers the app through this Android Application subclass
// (AvaloniaMainActivity is no longer generic). Without it the activity cannot
// initialize the AvaloniaView and the app crashes at startup.
[Application]
public class OpenSpritpreiseApplication : AvaloniaAndroidApplication<OpenSpritpreise.App>
{
    protected OpenSpritpreiseApplication(nint javaReference, JniHandleOwnership transfer)
        : base(javaReference, transfer)
    {
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        return base.CustomizeAppBuilder(builder)
            .WithInterFont();
    }
}