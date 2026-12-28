using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Messaging;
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

    private static void Register(IServiceCollection services, Application app, Action<ViewManagerConfig> configureViews)
    {
        if (app.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            throw new InvalidOperationException("Avalonia 데스크톱 수명이 필요합니다.");
        services.TryAddSingleton(desktop);
        services.TryAddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        services.TryAddSingleton(sp =>
        {
            var config = new ViewManagerConfig
            {
                ViewFactory = type => ActivatorUtilities.GetServiceOrCreateInstance(sp, type),
                ViewAssemblies = [app.GetType().Assembly]
            };
            configureViews?.Invoke(config);
            return config;
        });
        services.TryAddSingleton<ViewManager>();
        services.TryAddSingleton<IViewManager>(sp => sp.GetRequiredService<ViewManager>());
        services.TryAddSingleton<IWindowManager, WindowManager>();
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
        var session = new DesktopSession(app, desktop, host);
        if (!sessions.TryAdd(app, session))
            throw new InvalidOperationException("이미 호스트가 연결된 앱입니다.");
        return session.StartAsync(launch, cancellationToken);
    }

    public static Task ShutdownGyedoAsync(this Application app, int exitCode = 0)
    {
        Dispatcher.UIThread.VerifyAccess();
        return sessions.TryGetValue(app, out var session)
            ? session.ShutdownAsync(exitCode)
            : throw new InvalidOperationException("먼저 StartGyedoAsync를 호출하세요.");
    }

    private sealed class DesktopSession(Application app, IClassicDesktopStyleApplicationLifetime desktop, IHost host)
    {
        private readonly ShutdownMode originalMode = desktop.ShutdownMode;
        private readonly IDispatcher previousDispatcher = Execute.Dispatcher;
        private IDisposable closedSubscription;
        private CancellationTokenRegistration stopping;
        private Task shutdown;
        private bool disposed;

        public async Task StartAsync(Func<Task> launch, CancellationToken cancellationToken)
        {
            Execute.Dispatcher = new ApplicationDispatcher();
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            desktop.ShutdownRequested += this.OnShutdownRequested;
            this.closedSubscription = Window.WindowClosedEvent.AddClassHandler<Window>((window, _) =>
            {
                bool main = desktop.MainWindow == window;
                Dispatcher.UIThread.Post(() =>
                {
                    if (!this.disposed && ((this.originalMode == ShutdownMode.OnLastWindowClose && desktop.Windows.Count == 0)
                        || (this.originalMode == ShutdownMode.OnMainWindowClose && main)))
                        this.RequestShutdown();
                });
            });
            try
            {
                var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
                this.stopping = lifetime.ApplicationStopping.Register(() => Dispatcher.UIThread.Post(this.RequestShutdown));
                await host.StartAsync(cancellationToken);
                if (!lifetime.ApplicationStopping.IsCancellationRequested) await launch();
            }
            catch
            {
                await this.DisposeHostAsync();
                throw;
            }
        }

        private void OnShutdownRequested(object sender, ShutdownRequestedEventArgs e)
        {
            if (e.Cancel || this.disposed) return;
            e.Cancel = true;
            this.RequestShutdown();
        }

        private async void RequestShutdown()
        {
            if (!this.disposed) await this.ShutdownAsync(0);
        }

        public Task ShutdownAsync(int exitCode)
        {
            if (this.shutdown is { IsCompleted: false } || this.disposed) return this.shutdown ?? Task.CompletedTask;
            return this.shutdown = this.ShutdownCoreAsync(exitCode);
        }

        private async Task ShutdownCoreAsync(int exitCode)
        {
            await Dispatcher.UIThread.InvokeAsync(() => { });
            if (!await host.Services.GetRequiredService<IWindowManager>().CloseAllAsync()) return;
            try { await this.DisposeHostAsync(); }
            finally { desktop.Shutdown(exitCode); }
        }

        private async Task DisposeHostAsync()
        {
            if (this.disposed) return;
            this.disposed = true;
            this.stopping.Dispose();
            this.closedSubscription.Dispose();
            desktop.ShutdownRequested -= this.OnShutdownRequested;
            desktop.ShutdownMode = this.originalMode;
            sessions.Remove(app);
            try { await host.StopAsync(); }
            finally
            {
                try
                {
                    if (host is IAsyncDisposable asyncHost) await asyncHost.DisposeAsync();
                    else host.Dispose();
                }
                finally { Execute.Dispatcher = this.previousDispatcher; }
            }
        }
    }
}
