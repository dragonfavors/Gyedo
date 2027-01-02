using Android.App;
using Android.Runtime;
using Avalonia.Android;

namespace Company.GyedoAvalonia1.Android;

[Application]
public sealed class MainApplication : AvaloniaAndroidApplication<App>
{
    public MainApplication(nint handle, JniHandleOwnership ownership) : base(handle, ownership) { }
}
