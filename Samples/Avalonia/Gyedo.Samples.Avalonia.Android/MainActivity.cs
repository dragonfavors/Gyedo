using Android.App;
using Android.Content.PM;
using Avalonia.Android;

namespace Gyedo.Samples.Gallery.Android;

[Activity(Label = "Gyedo.Samples.Avalonia", MainLauncher = true, Exported = true,
    Theme = "@style/Theme.AppCompat.DayNight.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity { }
