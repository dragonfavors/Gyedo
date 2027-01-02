using System.Threading.Tasks;
using Avalonia;
using Avalonia.Browser;
using Gyedo.Samples.Gallery;

internal static class Program
{
    public static Task Main(string[] args) => AppBuilder.Configure<App>().StartBrowserAppAsync("out");
}
