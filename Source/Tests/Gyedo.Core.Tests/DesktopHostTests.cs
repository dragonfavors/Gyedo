using Gyedo.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Gyedo.Core.Tests;

[TestFixture]
public class DesktopHostTests
{
    private sealed class Session : DesktopHost<IWindowLifetime>
    {
        public List<int> Exits { get; } = new();
        public int DetachCount { get; private set; }

        protected override void Post(Action action) => action();
        protected override void Detach() => this.DetachCount++;
        protected override Task ExitAsync(int code)
        {
            this.Exits.Add(code);
            return Task.CompletedTask;
        }
    }

    private readonly TimeSpan timeout = TimeSpan.FromSeconds(5);
    private Mock<IHost> host;
    private Mock<IWindowLifetime> windows;
    private Session session;

    [SetUp]
    public void SetUp()
    {
        this.session = new Session();
        this.windows = new Mock<IWindowLifetime>();
        this.windows.Setup(x => x.CloseAllAsync()).ReturnsAsync(true);
        this.host = new Mock<IHost>();
        var services = new ServiceCollection()
            .AddSingleton(Mock.Of<IHostApplicationLifetime>())
            .AddSingleton(this.windows.Object)
            .BuildServiceProvider();
        this.host.SetupGet(x => x.Services).Returns(services);
        this.host.Setup(x => x.Dispose()).Callback(services.Dispose);
    }

    [TearDown]
    public void TearDown() => this.session.Dispose();

    [Test]
    public async Task SynchronousStartFromLaunchJoinsTheOriginalStart()
    {
        Task nested = null;
        Task start = this.session.StartAsync(() => this.host.Object, () =>
        {
            nested = this.session.StartAsync(() => this.host.Object, () => Task.CompletedTask);
            return Task.CompletedTask;
        });
        await start.WaitAsync(this.timeout);
        Assert.That(nested, Is.SameAs(start));
        this.host.Verify(x => x.StartAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task SynchronousShutdownFromGuardJoinsTheOriginalShutdown()
    {
        await this.session.StartAsync(() => this.host.Object, () => Task.CompletedTask);
        Task nested = null;
        int calls = 0;
        this.windows.Setup(x => x.CloseAllAsync()).Returns(() =>
        {
            if (++calls == 1) nested = this.session.ShutdownAsync(8);
            return Task.FromResult(true);
        });

        Task shutdown = this.session.ShutdownAsync(7);
        await shutdown.WaitAsync(this.timeout);
        Assert.That(nested, Is.SameAs(shutdown));
        Assert.That(calls, Is.EqualTo(1));
        Assert.That(this.session.Exits, Is.EqualTo(new[] { 7 }));
        this.host.Verify(x => x.StopAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task ForcedDisposalDuringStartupDoesNotLaunchAWindowAfterExit()
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        this.host.Setup(x => x.StartAsync(It.IsAny<CancellationToken>())).Returns(ready.Task);
        int launches = 0;
        var start = this.session.StartAsync(() => this.host.Object, () =>
        {
            launches++;
            return Task.CompletedTask;
        });
        this.session.Dispose();
        ready.SetResult();
        await start.WaitAsync(this.timeout);
        Assert.That(launches, Is.Zero);
        Assert.That(this.session.DetachCount, Is.EqualTo(1));
        this.host.Verify(x => x.Dispose(), Times.Once);
    }

    [Test]
    public async Task LaunchCanAwaitShutdownAfterAnAsynchronousStartup()
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        this.host.Setup(x => x.StartAsync(It.IsAny<CancellationToken>())).Returns(ready.Task);
        var start = this.session.StartAsync(() => this.host.Object, () => this.session.ShutdownAsync(4));
        ready.SetResult();
        await start.WaitAsync(this.timeout);
        Assert.That(this.session.Exits, Is.EqualTo(new[] { 4 }));
        this.host.Verify(x => x.Dispose(), Times.Once);
    }

    [Test]
    public async Task ShutdownAfterFailedLaunchCanStillExitWithoutUsingDisposedServices()
    {
        var error = new InvalidOperationException("첫 창 표시 실패");
        var failure = Assert.ThrowsAsync<InvalidOperationException>(() =>
            this.session.StartAsync(() => this.host.Object, () => Task.FromException(error)));
        Assert.That(failure, Is.SameAs(error));
        Assert.That(this.session.DetachCount, Is.EqualTo(1));
        await this.session.ShutdownAsync(1);
        await this.session.ShutdownAsync(1);
        Assert.That(this.session.Exits, Is.EqualTo(new[] { 1 }));
        this.host.Verify(x => x.Dispose(), Times.Once);
    }

    [Test]
    public async Task FailedStopDisposesOnceAndExitsWithNonzeroStatus()
    {
        var error = new InvalidOperationException("서비스 종료 실패");
        this.host.Setup(x => x.StopAsync(It.IsAny<CancellationToken>())).ThrowsAsync(error);
        await this.session.StartAsync(() => this.host.Object, () => Task.CompletedTask);
        var failure = Assert.ThrowsAsync<InvalidOperationException>(() => this.session.ShutdownAsync());
        Assert.That(failure, Is.SameAs(error));
        Assert.That(this.session.Exits, Is.EqualTo(new[] { 1 }));
        Assert.That(this.session.DetachCount, Is.EqualTo(1));
        this.host.Verify(x => x.Dispose(), Times.Once);
    }
}
