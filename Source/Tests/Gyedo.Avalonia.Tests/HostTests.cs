using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.NUnit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;

namespace Gyedo.Avalonia.Tests;

[TestFixture, NonParallelizable]
public class HostTests
{
    private sealed class Probe : IHostedService, IAsyncDisposable
    {
        public bool Started { get; private set; }
        public int StopCount { get; private set; }
        public int DisposeCount { get; private set; }
        public Task Startup { get; init; } = Task.CompletedTask;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            this.Started = true;
            return this.Startup.WaitAsync(cancellationToken);
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            this.StopCount++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            this.DisposeCount++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class TestBootstrapper(Probe probe) : Bootstrapper<EditorViewModel>
    {
        public int LaunchCount { get; private set; }
        public Action BeforeLaunch { get; set; }

        protected override void ConfigureServices(IServiceCollection services) =>
            services.AddHostedService(_ => probe);

        protected override Task LaunchAsync()
        {
            this.LaunchCount++;
            this.BeforeLaunch?.Invoke();
            return base.LaunchAsync();
        }
    }

    [AvaloniaTest]
    public async Task DefaultBootstrapperStartsOnceAndSkipsLaunchWhenStoppedDuringStartup()
    {
        var desktop = new Mock<IClassicDesktopStyleApplicationLifetime>();
        desktop.SetupProperty(x => x.ShutdownMode, ShutdownMode.OnExplicitShutdown);
        var app = new Application { ApplicationLifetime = desktop.Object };
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var probe = new Probe { Startup = gate.Task };
        var bootstrapper = new TestBootstrapper(probe);
        var start = bootstrapper.StartAsync(app);
        Assert.That(bootstrapper.StartAsync(app), Is.SameAs(start));
        Assert.That(probe.Started, Is.True);
        var stop = app.ShutdownGyedoAsync();
        Assert.That(stop.IsCompleted, Is.False);
        gate.SetResult();
        await Task.WhenAll(start, stop).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(bootstrapper.LaunchCount, Is.Zero);
        Assert.That(probe.StopCount, Is.EqualTo(1));
        Assert.That(probe.DisposeCount, Is.EqualTo(1));
        desktop.Verify(x => x.Shutdown(0), Times.Once);
    }

    [AvaloniaTest]
    public async Task HostStopWhileAServiceIsStartingExitsNormallyWithoutShowingAWindow()
    {
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var desktop = new Mock<IClassicDesktopStyleApplicationLifetime>();
        desktop.SetupProperty(x => x.ShutdownMode, ShutdownMode.OnExplicitShutdown);
        desktop.Setup(x => x.Shutdown(0)).Callback(() => exited.TrySetResult());
        var app = new Application { ApplicationLifetime = desktop.Object };
        var probe = new Probe { Startup = Task.Delay(Timeout.Infinite) };
        var bootstrapper = new TestBootstrapper(probe);
        var startup = bootstrapper.StartAsync(app);
        Assert.That(probe.Started, Is.True);
        bootstrapper.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
        await Task.WhenAll(startup, exited.Task).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(bootstrapper.LaunchCount, Is.Zero);
        Assert.That(probe.StopCount, Is.EqualTo(1));
        Assert.That(probe.DisposeCount, Is.EqualTo(1));
        desktop.Verify(x => x.Shutdown(0), Times.Once);
    }

    [AvaloniaTest]
    public async Task DefaultBootstrapperResolvesOneRootAndRespondsToHostShutdown()
    {
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var desktop = new Mock<IClassicDesktopStyleApplicationLifetime>();
        desktop.SetupProperty(x => x.ShutdownMode, ShutdownMode.OnExplicitShutdown);
        desktop.SetupProperty(x => x.MainWindow);
        desktop.Setup(x => x.Shutdown(0)).Callback(() => exited.TrySetResult());
        var app = new Application { ApplicationLifetime = desktop.Object };
        var probe = new Probe();
        var bootstrapper = new TestBootstrapper(probe);
        Task nested = null;
        bootstrapper.BeforeLaunch = () => nested = bootstrapper.StartAsync(app);
        var start = bootstrapper.StartAsync(app);
        await start;
        Assert.That(nested, Is.SameAs(start));
        Assert.That(bootstrapper.StartAsync(app), Is.SameAs(start));
        var model = bootstrapper.Services.GetRequiredService<EditorViewModel>();
        Assert.That(desktop.Object.MainWindow.DataContext, Is.SameAs(model));
        Assert.That(bootstrapper.LaunchCount, Is.EqualTo(1));
        bootstrapper.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
        await exited.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(model.CloseCount, Is.EqualTo(1));
        Assert.That(probe.DisposeCount, Is.EqualTo(1));
    }

    [AvaloniaTest]
    public async Task CustomHostStartsBeforeLaunchAndStopsOnceAfterCloseIsAllowed()
    {
        var previous = Execute.Dispatcher;
        var desktop = new Mock<IClassicDesktopStyleApplicationLifetime>();
        desktop.SetupProperty(x => x.ShutdownMode, ShutdownMode.OnExplicitShutdown);
        desktop.SetupProperty(x => x.MainWindow);
        var app = new Application { ApplicationLifetime = desktop.Object };
        var builder = Host.CreateApplicationBuilder();
        var probe = new Probe();
        builder.Services.AddHostedService(_ => probe);
        builder.ConfigureGyedo(app);
        var host = builder.Build();
        var editor = new EditorViewModel { AllowClose = false };
        await app.StartGyedoAsync(host, async () =>
        {
            Assert.That(probe.Started, Is.True);
            Assert.That(Execute.Dispatcher, Is.InstanceOf<ApplicationDispatcher>());
            await host.Services.GetRequiredService<IWindowService>().ShowWindowAsync(editor);
        });
        Assert.That(desktop.Object.MainWindow, Is.InstanceOf<EditorView>());
        await app.ShutdownGyedoAsync();
        Assert.That(editor.IsActive, Is.True);
        Assert.That(probe.StopCount, Is.Zero);
        editor.AllowClose = true;
        await Task.WhenAll(app.ShutdownGyedoAsync(7), app.ShutdownGyedoAsync(7));
        Assert.That(editor.CloseCount, Is.EqualTo(1));
        Assert.That(probe.StopCount, Is.EqualTo(1));
        Assert.That(probe.DisposeCount, Is.EqualTo(1));
        Assert.That(Execute.Dispatcher, Is.SameAs(previous));
        desktop.Verify(x => x.Shutdown(7), Times.Once);
    }

    [AvaloniaTest]
    public async Task FailedConfigurationReleasesTheApplicationForAnotherBootstrapper()
    {
        var previous = Execute.Dispatcher;
        var desktop = new Mock<IClassicDesktopStyleApplicationLifetime>();
        desktop.SetupProperty(x => x.ShutdownMode, ShutdownMode.OnLastWindowClose);
        desktop.SetupProperty(x => x.MainWindow);
        var app = new Application { ApplicationLifetime = desktop.Object };
        var invalid = new Bootstrapper<InvalidRoot>();
        Assert.ThrowsAsync<AggregateException>(() => invalid.StartAsync(app));
        Assert.That(desktop.Object.ShutdownMode, Is.EqualTo(ShutdownMode.OnLastWindowClose));
        Assert.That(Execute.Dispatcher, Is.SameAs(previous));

        await new Bootstrapper<EditorViewModel>().StartAsync(app);
        Assert.That(desktop.Object.MainWindow, Is.InstanceOf<EditorView>());
        await app.ShutdownGyedoAsync();
        Assert.That(Execute.Dispatcher, Is.SameAs(previous));
        desktop.Verify(x => x.Shutdown(0), Times.Once);
    }

    private sealed class InvalidRoot(IDisposable dependency)
    {
        public IDisposable Dependency { get; } = dependency;
    }

    [AvaloniaTest]
    public async Task FailedLaunchRestoresTheDesktopAndDisposesTheHost()
    {
        var previous = Execute.Dispatcher;
        var desktop = new Mock<IClassicDesktopStyleApplicationLifetime>();
        desktop.SetupProperty(x => x.ShutdownMode, ShutdownMode.OnLastWindowClose);
        var app = new Application { ApplicationLifetime = desktop.Object };
        var probe = new Probe();
        var host = Host.CreateDefaultBuilder().ConfigureGyedo(app)
            .ConfigureServices((_, services) => services.AddHostedService(_ => probe)).Build();
        var error = new InvalidOperationException("첫 창 생성 실패");
        try
        {
            await app.StartGyedoAsync(host, () => Task.FromException(error));
            Assert.Fail("시작 오류가 전달되어야 합니다.");
        }
        catch (InvalidOperationException actual) { Assert.That(actual, Is.SameAs(error)); }
        Assert.That(probe.StopCount, Is.EqualTo(1));
        Assert.That(probe.DisposeCount, Is.EqualTo(1));
        Assert.That(desktop.Object.ShutdownMode, Is.EqualTo(ShutdownMode.OnLastWindowClose));
        Assert.That(Execute.Dispatcher, Is.SameAs(previous));
    }
}
