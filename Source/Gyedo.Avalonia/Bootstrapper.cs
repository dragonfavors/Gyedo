using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Gyedo.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Gyedo.Avalonia;

/// <summary>앱의 실행 환경에 맞춰 호스트와 첫 화면을 시작합니다.</summary>
public class Bootstrapper<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TRoot> : DesktopBootstrapper where TRoot : class
{
    private DesktopHost<IWindowManager> session;
    private Application application;
    public IServiceProvider Services => this.session?.Host?.Services;
    protected TRoot RootViewModel => this.Services.GetRequiredService<TRoot>();

    protected override HostApplicationBuilder CreateHostBuilder(string[] args) =>
        this.application.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime
            ? base.CreateHostBuilder(args)
            : Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { Args = args });

    protected override void DefaultConfigureServices(IServiceCollection services)
    {
        GyedoHostingExtensions.Register(services, this.application, null);
        AddRoot<TRoot>(services);
    }

    protected override Task LaunchAsync() =>
        this.Services.GetRequiredService<IWindowService>().ShowWindowAsync(this.RootViewModel);

    public Task StartAsync(Application app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (this.application != null && this.application != app)
            throw new InvalidOperationException("이미 다른 앱에 연결된 Bootstrapper입니다.");

        this.session ??= GyedoHostingExtensions.CreateSession(app);
        this.application = app;
        var args = (app.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Args ?? [];
        return this.session.StartAsync(() => this.CreateHost(args), this.LaunchAsync);
    }
}
