using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Gyedo.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Gyedo.Avalonia;

/// <summary>호스트가 서비스를 시작한 뒤 루트 ViewModel을 창으로 표시합니다.</summary>
public class Bootstrapper<TRoot> : DesktopBootstrapper where TRoot : class
{
    private DesktopHost<IWindowManager> session;
    private Application application;
    public IServiceProvider Services => this.session?.Host?.Services;
    protected TRoot RootViewModel => this.Services.GetRequiredService<TRoot>();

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
        if (app.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            throw new InvalidOperationException("Avalonia 데스크톱 수명이 필요합니다.");
        if (this.application != null && this.application != app)
            throw new InvalidOperationException("이미 다른 앱에 연결된 Bootstrapper입니다.");

        this.session ??= GyedoHostingExtensions.CreateSession(app, desktop);
        this.application = app;
        return this.session.StartAsync(() => this.CreateHost(desktop.Args), this.LaunchAsync);
    }
}
