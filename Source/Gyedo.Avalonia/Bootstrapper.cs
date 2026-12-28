using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Gyedo.Avalonia;

/// <summary>호스트가 서비스를 시작한 뒤 루트 ViewModel을 창으로 표시합니다.</summary>
public class Bootstrapper<TRoot> where TRoot : class
{
    public IServiceProvider Services { get; private set; }
    protected TRoot RootViewModel => this.Services.GetRequiredService<TRoot>();

    protected virtual void ConfigureHost(HostApplicationBuilder builder) { }
    protected virtual void ConfigureServices(IServiceCollection services) { }
    protected virtual Task LaunchAsync() =>
        this.Services.GetRequiredService<IWindowService>().ShowWindowAsync(this.RootViewModel);

    public Task StartAsync(Application app)
    {
        if (app.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            throw new InvalidOperationException("Avalonia 데스크톱 수명이 필요합니다.");

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = desktop.Args, ContentRootPath = AppContext.BaseDirectory
        });
        builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        }));
        this.ConfigureHost(builder);
        this.ConfigureServices(builder.Services);
        if (!typeof(TRoot).IsAbstract) builder.Services.TryAddSingleton<TRoot>();
        builder.ConfigureGyedo(app);
        var host = builder.Build();
        this.Services = host.Services;
        return app.StartGyedoAsync(host, this.LaunchAsync);
    }
}
