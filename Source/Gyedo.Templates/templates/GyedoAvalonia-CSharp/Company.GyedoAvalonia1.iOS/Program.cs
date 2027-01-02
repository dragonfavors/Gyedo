using Avalonia.iOS;
using Foundation;
using UIKit;
using Company.GyedoAvalonia1;

[Register("AppDelegate")]
public partial class AppDelegate : AvaloniaAppDelegate<App> { }

internal static class Program
{
    public static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}
