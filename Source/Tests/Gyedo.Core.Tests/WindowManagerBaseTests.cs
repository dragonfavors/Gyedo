using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;

namespace Gyedo.Core.Tests;

[TestFixture]
public class WindowManagerBaseTests
{
    private sealed class TestScreen : Screen
    {
        public Func<Task<bool>> Guard { get; set; } = () => Task.FromResult(true);
        public Func<Task> Cleanup { get; set; } = () => Task.CompletedTask;
        public int GuardCalls { get; private set; }
        public int CleanupCalls { get; private set; }

        public override Task<bool> CanCloseAsync()
        {
            this.GuardCalls++;
            return this.Guard();
        }

        protected override Task OnClosedAsync()
        {
            this.CleanupCalls++;
            return this.Cleanup();
        }
    }

    // 실제 창 이벤트와 같은 순서로 Closing/Closed를 발생시키는 UI 독립 테스트입니다.
    private sealed class TestManager : WindowManagerBase<object>
    {
        public bool FailShow { get; set; }
        public List<object> Closed { get; } = new();
        protected override WindowSession CreateSession(object model, bool dialog, object owner) => new Session(model, this.Closed);

        protected override void ShowWindow(object window, object owner)
        {
            if (this.FailShow) throw new InvalidOperationException("표시 실패");
        }

        protected override Task<bool?> ShowModalAsync(object window, object owner) => throw new NotSupportedException();

        private sealed class Session(object model, List<object> closed)
            : WindowSession(model, model, SynchronousDispatcher.Instance)
        {
            private bool subscribed;
            protected override void Subscribe() => this.subscribed = true;
            protected override void Unsubscribe() => this.subscribed = false;

            protected override void CloseWindow(bool? result)
            {
                var args = new CancelEventArgs();
                if (this.subscribed) this.OnClosing(this.Window, args);
                if (args.Cancel) return;
                closed.Add(this.Window);
                if (this.subscribed) this.OnClosed(this.Window, EventArgs.Empty);
            }
        }
    }

    [Test]
    public async Task BatchCloseDoesNotCloseAnyWindowOnVetoAndRetriesInReverseOrder()
    {
        var manager = new TestManager();
        var owner = new TestScreen { Guard = () => Task.FromResult(false) };
        var child = new TestScreen();
        await manager.ShowWindowAsync(owner);
        await manager.ShowWindowAsync(child, owner);
        Assert.That(await manager.CloseAllAsync(), Is.False);
        Assert.That(manager.Closed, Is.Empty);
        Assert.That(owner.IsActive && child.IsActive, Is.True);

        owner.Guard = () => Task.FromResult(true);
        Assert.That(await manager.CloseAllAsync(), Is.True);
        Assert.That(manager.Closed, Is.EqualTo(new[] { child, owner }));
        Assert.That(owner.GuardCalls, Is.EqualTo(2));
        Assert.That(child.GuardCalls, Is.EqualTo(2));
        Assert.That(child.Parent, Is.Null);
    }

    [Test]
    public async Task NativeRequestDuringBatchGuardCannotBypassAnotherWindowsVeto()
    {
        var manager = new TestManager();
        var decision = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = new TestScreen { Guard = () => decision.Task };
        var child = new TestScreen();
        await manager.ShowWindowAsync(owner);
        await manager.ShowWindowAsync(child, owner);
        var batch = manager.CloseAllAsync();
        var single = child.RequestCloseAsync();
        Assert.That(manager.CloseAllAsync(), Is.SameAs(batch));
        Assert.That(single.IsCompleted, Is.False);
        decision.SetResult(false);
        Assert.That(await single, Is.False);
        Assert.That(await batch, Is.False);
        Assert.That(child.GuardCalls, Is.EqualTo(1));
        Assert.That(manager.Closed, Is.Empty);
    }

    [Test]
    public async Task BatchJoinsPendingSingleCloseWithoutRepeatingGuard()
    {
        var manager = new TestManager();
        var decision = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var screen = new TestScreen { Guard = () => decision.Task };
        await manager.ShowWindowAsync(screen);
        var single = screen.RequestCloseAsync();
        var batch = manager.CloseAllAsync();
        decision.SetResult(true);
        Assert.That(await single, Is.True);
        Assert.That(await batch, Is.True);
        Assert.That(screen.GuardCalls, Is.EqualTo(1));
        Assert.That(screen.CleanupCalls, Is.EqualTo(1));
    }

    [Test]
    public async Task GuardThatOpensAnotherWindowDoesNotLeaveItUnguardedOnExit()
    {
        var manager = new TestManager();
        var other = new TestScreen();
        var first = new TestScreen { Guard = async () => { await manager.ShowWindowAsync(other); return true; } };
        await manager.ShowWindowAsync(first);
        Assert.That(await manager.CloseAllAsync(), Is.False);
        Assert.That(manager.Closed, Is.Empty);
        first.Guard = () => Task.FromResult(true);
        Assert.That(await manager.CloseAllAsync(), Is.True);
        Assert.That(manager.Closed, Is.EqualTo(new[] { other, first }));
    }

    [Test]
    public async Task SynchronousReentryFromGuardJoinsTheFirstRequest()
    {
        var manager = new TestManager();
        var screen = new TestScreen();
        Task<bool> nested = null;
        screen.Guard = () =>
        {
            if (screen.GuardCalls == 1) nested = screen.RequestCloseAsync();
            return Task.FromResult(true);
        };
        await manager.ShowWindowAsync(screen);
        Task<bool> outer = screen.RequestCloseAsync();
        Assert.That(await outer, Is.True);
        Assert.That(nested, Is.SameAs(outer));
        Assert.That(screen.GuardCalls, Is.EqualTo(1));
        Assert.That(manager.Closed.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task FailedCleanupCanBeRetriedWithoutLosingTheParent()
    {
        var manager = new TestManager();
        var screen = new TestScreen { Cleanup = () => Task.FromException(new InvalidOperationException("정리 실패")) };
        await manager.ShowWindowAsync(screen);
        Assert.ThrowsAsync<InvalidOperationException>(() => screen.RequestCloseAsync());
        Assert.That(screen.Parent, Is.Not.Null);
        Assert.That(manager.Closed, Is.Empty);
        screen.Cleanup = () => Task.CompletedTask;
        Assert.That(await screen.RequestCloseAsync(), Is.True);
        Assert.That(screen.CleanupCalls, Is.EqualTo(2));
        Assert.That(screen.Parent, Is.Null);
    }

    [Test]
    public async Task FailedShowRemovesTheSessionEvenWhenTheGuardWouldVeto()
    {
        var manager = new TestManager { FailShow = true };
        var screen = new TestScreen { Guard = () => Task.FromResult(false) };
        Assert.ThrowsAsync<InvalidOperationException>(() => manager.ShowWindowAsync(screen));
        Assert.That(screen.Parent, Is.Null);
        Assert.That(screen.CleanupCalls, Is.EqualTo(1));
        Assert.That(screen.GuardCalls, Is.Zero);
        Assert.That(await manager.CloseAllAsync(), Is.True);
        Assert.That(manager.Closed.Count, Is.EqualTo(1));
    }
}
