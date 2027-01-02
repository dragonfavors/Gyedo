using System.Windows;
using Gyedo.Samples.CustomStartup;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Gyedo.Samples.Playground;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var app = new App();
        if (args.Contains("--custom-startup"))
            app.Startup += async (_, _) => await StartCustomHostAsync(app);
        else
            app.InitializeComponent();
        return app.Run();
    }

    // 데스크톱 시작점을 직접 구성하는 예제도 같은 실행 파일로 실행합니다.
    private static async Task StartCustomHostAsync(Application app)
    {
        var host = Host.CreateDefaultBuilder()
            .UseContentRoot(AppContext.BaseDirectory)
            .ConfigureGyedo(app, views =>
            {
                views.ViewModelNameSuffix = "VM";
                views.ViewNameSuffix = "Window";
            })
            .ConfigureServices((_, services) => services.AddSingleton<MainVM>())
            .Build();
        try
        {
            if (await app.StartGyedoAsync(host))
                await host.Services.GetRequiredService<IWindowService>()
                    .ShowWindowAsync(host.Services.GetRequiredService<MainVM>());
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.TraceError("앱 시작 실패: {0}", error);
            await app.ShutdownGyedoAsync(1);
        }
    }
}
