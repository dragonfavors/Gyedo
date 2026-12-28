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
    private static readonly ConditionalWeakTable<Application, DesktopSession> sessions = new();

    public static HostApplicationBuilder ConfigureGyedo(this HostApplicationBuilder builder, Application app,
        Action<ViewManagerConfig> configureViews = null)
    {
        Register(builder.Services, app, configureViews);
        return builder;
    }

    public static IHostBuilder ConfigureGyedo(this IHostBuilder builder, Application app,
        Action<ViewManagerConfig> configureViews = null) =>
        builder.ConfigureServices((_, services) => Register(services, app, configureViews));

    internal static void Register(IServiceCollection services, Application app, Action<ViewManagerConfig> configureViews)
    {
        if (app.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            throw new InvalidOperationException("Avalonia 데스크톱 수명이 필요합니다.");
        services.TryAddSingleton(desktop);
        DesktopBootstrapper.AddServices<IViewManager, ViewManager, IWindowManager, WindowManager>(services,
            sp => DesktopBootstrapper.CreateViewConfig(sp, app.GetType().Assembly, configureViews));
        services.TryAddSingleton<IWindowService>(sp => sp.GetRequiredService<IWindowManager>());
    }

    /// <summary>앱이 만든 호스트의 시작과 첫 화면 표시를 기다립니다. 이후 호스트는 Gyedo가 정리합니다.</summary>
    public static Task StartGyedoAsync(this Application app, IHost host, Func<Task> launch,
        CancellationToken cancellationToken = default)
    {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(launch);
        var desktop = host.Services.GetRequiredService<IClassicDesktopStyleApplicationLifetime>();
        if (app.ApplicationLifetime != desktop)
            throw new InvalidOperationException("같은 Application으로 ConfigureGyedo를 호출하세요.");
        return CreateSession(app, desktop).StartAsync(() => host, launch, cancellationToken);
    }

    internal static DesktopHost<IWindowManager> CreateSession(Application app, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Dispatcher.UIThread.VerifyAccess();
        var session = new DesktopSession(app, desktop);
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

    private sealed class DesktopSession(Application app, IClassicDesktopStyleApplicationLifetime desktop) : DesktopHost<IWindowManager>
    {
        private readonly ShutdownMode originalMode = desktop.ShutdownMode;
        private readonly IDispatcher previousDispatcher = Execute.Dispatcher;
        private IDisposable closedSubscription;
        private bool detached;

        protected override void Attach()
        {
            Execute.Dispatcher = new ApplicationDispatcher();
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

        protected override void Post(Action action) => Dispatcher.UIThread.Post(action);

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
            Execute.Dispatcher = this.previousDispatcher;
            sessions.Remove(app);
        }
    }
}
