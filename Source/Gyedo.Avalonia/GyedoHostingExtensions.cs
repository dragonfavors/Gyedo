using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Gyedo.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Gyedo.Avalonia;

public static class GyedoHostingExtensions
{
    private static readonly ConditionalWeakTable<Application, AppSession> sessions = new();

    public static HostApplicationBuilder ConfigureGyedo(this HostApplicationBuilder builder, Application app,
        Action<ViewManagerConfig> configureViews = null)
    {
        Register(builder.Services, app, configureViews);
        return builder;
    }

    public static IHostBuilder ConfigureGyedo(this IHostBuilder builder, Application app,
        Action<ViewManagerConfig> configureViews = null) =>
        builder.ConfigureServices((_, services) => Register(services, app, configureViews));

    /// <summary>데스크톱에서도 기본 IWindowService를 앱 내부 화면 방식으로 설정합니다.</summary>
    public static IServiceCollection UseInAppWindowService(this IServiceCollection services) =>
        services.Replace(ServiceDescriptor.Singleton<IWindowService>(sp => sp.GetRequiredService<IInAppWindowService>()));

    internal static void Register(IServiceCollection services, Application app, Action<ViewManagerConfig> configureViews)
    {
        ArgumentNullException.ThrowIfNull(app);
        services.AddSingleton(new Registration(app));
        var config = (IServiceProvider sp) => DesktopBootstrapper.CreateViewConfig(sp, app.GetType().Assembly, configureViews);
        switch (app.ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                services.TryAddSingleton(desktop);
                services.TryAddSingleton<IInAppWindowService, DesktopInAppWindowService>();
                break;
            case IActivityApplicationLifetime:
            case ISingleViewApplicationLifetime:
                services.AddSingleton<IHostLifetime, ViewHostLifetime>();
                services.TryAddSingleton(sp => new InAppWindowManager(sp.GetRequiredService<IViewManager>()));
                services.TryAddSingleton<IWindowManager>(sp => sp.GetRequiredService<InAppWindowManager>());
                services.TryAddSingleton<IInAppWindowService>(sp => sp.GetRequiredService<InAppWindowManager>());
                break;
            default:
                throw UnsupportedLifetime();
        }

        DesktopBootstrapper.AddServices<IViewManager, ViewManager, IWindowManager, WindowManager>(services, config);
        services.TryAddSingleton<IWindowService>(sp => sp.GetRequiredService<IWindowManager>());
    }

    private sealed record Registration(Application Application);

    // 모바일과 브라우저의 최상위 메시지 루프는 운영체제와 브라우저가 관리합니다.
    private sealed class ViewHostLifetime : IHostLifetime
    {
        public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private static InvalidOperationException UnsupportedLifetime() =>
        new("Avalonia 초기화 후 데스크톱, 단일 화면 또는 Android Activity 수명으로 시작하세요.");

    /// <summary>앱이 만든 호스트의 시작과 첫 화면 표시를 기다립니다. 이후 호스트는 Gyedo가 정리합니다.</summary>
    public static Task StartGyedoAsync(this Application app, IHost host, Func<Task> launch,
        CancellationToken cancellationToken = default)
    {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(launch);
        if (host.Services.GetService<Registration>()?.Application != app)
            throw new InvalidOperationException("같은 Application으로 ConfigureGyedo를 호출하세요.");
        return CreateSession(app).StartAsync(() => host, launch, cancellationToken);
    }

    internal static DesktopHost<IWindowManager> CreateSession(Application app)
    {
        Dispatcher.UIThread.VerifyAccess();
        AppSession session = app.ApplicationLifetime switch
        {
            IClassicDesktopStyleApplicationLifetime desktop => new DesktopSession(app, desktop),
            IActivityApplicationLifetime or ISingleViewApplicationLifetime => new SingleViewSession(app),
            _ => throw UnsupportedLifetime()
        };
        if (!sessions.TryAdd(app, session))
            throw new InvalidOperationException("이미 호스트가 연결된 앱입니다.");
        return session;
    }

    public static Task ShutdownGyedoAsync(this Application app, int exitCode = 0)
    {
        Dispatcher.UIThread.VerifyAccess();
        return sessions.TryGetValue(app, out var session)
            ? session.ShutdownAsync(exitCode)
            : throw new InvalidOperationException("먼저 StartGyedoAsync를 호출하세요.");
    }

    private abstract class AppSession(Application app) : DesktopHost<IWindowManager>
    {
        protected Application Application { get; } = app;
        private readonly IDispatcher previous = Execute.Dispatcher;
        protected override void Attach() => Execute.Dispatcher = new ApplicationDispatcher();
        protected override void Post(Action action) => Dispatcher.UIThread.Post(action);
        protected override void Detach()
        {
            Execute.Dispatcher = this.previous;
            sessions.Remove(this.Application);
        }
    }

    private sealed class SingleViewSession(Application app) : AppSession(app)
    {
        private InAppWindowManager manager;
        private Control previousView;
        private Func<Control> previousFactory;

        protected override void OnHostBuilt()
        {
            this.manager = this.Services.GetRequiredService<InAppWindowManager>();
            // Activity의 첫 View 요청은 비동기 서비스 시작이 끝나기 전에도 들어옵니다.
            if (this.Application.ApplicationLifetime is IActivityApplicationLifetime activity)
            {
                this.previousFactory = activity.MainViewFactory;
                activity.MainViewFactory = this.manager.CreateHost;
            }
            else if (this.Application.ApplicationLifetime is ISingleViewApplicationLifetime single)
            {
                this.previousView = single.MainView;
                single.MainView = this.manager.CreateHost();
            }
        }

        protected override Task ExitAsync(int exitCode) => Task.CompletedTask;

        protected override void Detach()
        {
            if (this.manager != null)
            {
                if (this.Application.ApplicationLifetime is IActivityApplicationLifetime activity)
                    activity.MainViewFactory = this.previousFactory;
                else if (this.Application.ApplicationLifetime is ISingleViewApplicationLifetime single)
                    single.MainView = this.previousView;
                this.manager.DetachHost();
            }
            base.Detach();
        }
    }

    private sealed class DesktopSession(Application app, IClassicDesktopStyleApplicationLifetime desktop) : AppSession(app)
    {
        private readonly ShutdownMode originalMode = desktop.ShutdownMode;
        private IDisposable closedSubscription;
        private bool detached;

        protected override void Attach()
        {
            base.Attach();
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            desktop.ShutdownRequested += this.OnShutdownRequested;
            this.closedSubscription = Window.WindowClosedEvent.AddClassHandler<Window>((window, _) =>
            {
                bool main = desktop.MainWindow == window;
                Dispatcher.UIThread.Post(() =>
                {
                    if (!this.detached && ((this.originalMode == ShutdownMode.OnLastWindowClose && desktop.Windows.Count == 0)
                        || (this.originalMode == ShutdownMode.OnMainWindowClose && main)))
                        this.RequestShutdown();
                });
            });
        }

        private void OnShutdownRequested(object sender, ShutdownRequestedEventArgs e)
        {
            if (e.Cancel || this.detached) return;
            e.Cancel = true;
            this.Post(this.RequestShutdown);
        }

        protected override Task ExitAsync(int exitCode)
        {
            desktop.Shutdown(exitCode);
            return Task.CompletedTask;
        }

        protected override void Detach()
        {
            this.detached = true;
            this.closedSubscription?.Dispose();
            desktop.ShutdownRequested -= this.OnShutdownRequested;
            desktop.ShutdownMode = this.originalMode;
            base.Detach();
        }
    }
}
