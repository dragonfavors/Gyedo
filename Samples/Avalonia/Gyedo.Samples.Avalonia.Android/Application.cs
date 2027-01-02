using Android.App;
using Android.Runtime;
using Avalonia.Android;

namespace Gyedo.Samples.Gallery.Android;

[Application]
public sealed class MainApplication : AvaloniaAndroidApplication<App>
{
    public MainApplication(nint handle, JniHandleOwnership ownership) : base(handle, ownership) { }
}
