using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Gyedo.Samples.Gallery;

public sealed class GalleryBootstrapper : Bootstrapper<Playground.ShellViewModel>
{
    protected override void ConfigureHost(HostApplicationBuilder builder) =>
        builder.Configuration["Greeting"] = SampleServices.Greeting;

    protected override void ConfigureServices(IServiceCollection services)
    {
        var desktop = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        services.AddPlayground(typeof(App).Assembly, desktop?.Args?.Contains("--live-reddit") == true);
        services.AddSingleton(sp => CreateViewConfig(sp, typeof(App).Assembly));
        services.AddSingleton<IViewManager, OverridingViewManager.CustomViewManager>();
        services.AddSingleton<OpenPage>(sp =>
        {
            var inApp = sp.GetRequiredService<IInAppWindowService>();
            return page => inApp.ShowWindowAsync(page);
        });
        services.AddSingleton<Func<Uri, Task>>(sp => async uri =>
        {
            var root = sp.GetRequiredService<Playground.ShellViewModel>();
            var view = sp.GetRequiredService<IViewManager>().GetView(root);
            if (view != null && TopLevel.GetTopLevel(view) is { } top)
                await top.Launcher.LaunchUriAsync(uri);
        });
    }
}
