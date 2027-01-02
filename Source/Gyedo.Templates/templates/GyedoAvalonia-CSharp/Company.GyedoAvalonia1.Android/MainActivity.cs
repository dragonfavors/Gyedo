using Android.App;
using Android.Content.PM;
using Avalonia.Android;

namespace Company.GyedoAvalonia1.Android;

[Activity(Label = "Company.GyedoAvalonia1", MainLauncher = true, Exported = true,
    Theme = "@style/Theme.AppCompat.DayNight.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity { }
