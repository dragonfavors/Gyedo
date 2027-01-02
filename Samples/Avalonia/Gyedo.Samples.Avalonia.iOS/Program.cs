using Avalonia.iOS;
using Foundation;
using UIKit;
using Gyedo.Samples.Gallery;

[Register("AppDelegate")]
public partial class AppDelegate : AvaloniaAppDelegate<App> { }

internal static class Program
{
    public static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}
