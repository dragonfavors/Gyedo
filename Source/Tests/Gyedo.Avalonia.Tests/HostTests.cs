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

        public Task StartAsync(CancellationToken cancellationToken)
        {
            this.Started = true;
            return Task.CompletedTask;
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
