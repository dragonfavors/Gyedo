using Gyedo.Hosting;
using Gyedo.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Gyedo;

/// <summary>WPF 이벤트와 리소스를 공통 호스트 수명주기에 연결합니다.</summary>
public abstract class HostBootstrapperBase : BootstrapperBase, IAsyncDisposable
{
    private readonly WpfSession session;
    private WpfHostLifetime lifetime;

    /// <summary>WPF 앱의 호스트를 초기화합니다.</summary>
    protected HostBootstrapperBase() => this.session = new WpfSession(this);

    /// <summary>시작한 Generic Host입니다.</summary>
    public IHost Host => this.session.Host;

    /// <summary>호스트의 서비스 공급자입니다.</summary>
    public IServiceProvider Services => this.session.Services;

    /// <summary>WPF 서비스와 사용자 지정 View 생성 규칙을 연결합니다.</summary>
    protected override void DefaultConfigureServices(IServiceCollection services) =>
        GyedoHostingExtensions.AddDefaultServices(services, this, sp =>
            DesktopBootstrapper.CreateViewConfig(sp, this.GetType().Assembly, config => config.ViewFactory = this.GetInstance));

    private protected virtual IHost BuildHost(string[] args)
    {
        this.lifetime = new WpfHostLifetime(this.Application, () => this.ShutdownAsync());
        return this.CreateHost(args, this.lifetime);
    }

    /// <inheritdoc/>
    public override Task StartAsync(string[] args, CancellationToken cancellationToken = default) =>
        this.session.StartAsync(() =>
        {
            this.Args = args ?? Array.Empty<string>();
            this.OnStart();
            return this.BuildHost(this.Args);
        }, this.LaunchWindowAsync, cancellationToken);

    private async Task LaunchWindowAsync()
    {
        this.Application?.Resources.Add(View.ViewManagerResourceKey, this.GetInstance(typeof(IViewManager)));
        this.Configure();
        await this.LaunchAsync();
        this.OnLaunch();
    }

    /// <inheritdoc/>
    public override object GetInstance(Type type) => ActivatorUtilities.GetServiceOrCreateInstance(this.Services, type);

    /// <summary>호스트와 서비스를 정리합니다.</summary>
    public Task StopAsync(CancellationToken cancellationToken = default) => this.session.StopAsync(cancellationToken);

    /// <summary>창의 종료 허용 여부를 확인하고 정리 후 WPF를 종료합니다.</summary>
    public Task ShutdownAsync(int exitCode = 0) => this.session.ShutdownAsync(exitCode);

    /// <inheritdoc/>
    public override void Dispose() => this.session.Dispose();

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => this.session.DisposeAsync();

    private sealed class WpfSession(HostBootstrapperBase owner) : DesktopHost<IWindowManager>
    {
        protected override void Post(Action action)
        {
            if (owner.Application == null) action();
            else if (owner.Application.Dispatcher is { HasShutdownStarted: false } dispatcher)
                dispatcher.BeginInvoke(action);
        }

        protected override Task ExitAsync(int exitCode) =>
            owner.Application?.Dispatcher is { HasShutdownStarted: false } dispatcher
                ? dispatcher.InvokeAsync(() => owner.Application.Shutdown(exitCode)).Task
                : Task.CompletedTask;

        protected override void Detach() => owner.lifetime?.Dispose();
    }
}
