using System.Threading.Tasks;
using Avalonia;
using Avalonia.Browser;
using Company.GyedoAvalonia1;

internal static class Program
{
    public static Task Main(string[] args) => AppBuilder.Configure<App>().WithInterFont().StartBrowserAppAsync("out");
}
