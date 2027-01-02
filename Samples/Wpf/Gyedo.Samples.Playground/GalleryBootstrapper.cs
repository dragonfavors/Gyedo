using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Gyedo.Samples.Gallery;

public sealed class GalleryBootstrapper : Bootstrapper<GalleryViewModel>
{
    protected override void ConfigureHost(HostApplicationBuilder builder) =>
        builder.Configuration["Greeting"] = SampleServices.Greeting;

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddPlayground(typeof(GalleryBootstrapper).Assembly, this.Args.Contains("--live-reddit"));
        services.AddSingleton<IViewManager, OverridingViewManager.CustomViewManager>();
        services.AddSingleton<OpenPage>(sp =>
            page => sp.GetRequiredService<GalleryViewModel>().ActivateItemAsync(page));
    }
}
