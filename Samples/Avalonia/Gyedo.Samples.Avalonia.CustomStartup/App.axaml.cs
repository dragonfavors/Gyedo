using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Gyedo.Samples.CustomStartup;

public partial class App : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        // 단일 인스턴스 검사 등 프레임워크 시작 전 작업을 이곳에 둡니다.
        return AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        if (Design.IsDesignMode || this.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;
        var builder = Host.CreateApplicationBuilder(desktop.Args);
        builder.ConfigureGyedo(this, views => views.ViewModelNameSuffix = "VM");
        builder.Services.AddSingleton<MainVM>();
        var host = builder.Build();
        Dispatcher.UIThread.Post(async () => await this.StartGyedoAsync(host, () =>
            host.Services.GetRequiredService<IWindowService>().ShowWindowAsync(host.Services.GetRequiredService<MainVM>())));
    }
}
