using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Avalonia.Headless.NUnit;
using Moq;
using NUnit.Framework;

namespace Gyedo.Avalonia.Tests;

[TestFixture, NonParallelizable]
public class CrossPlatformTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private static ISingleViewApplicationLifetime Single(Control view = null)
    {
        var mock = new Mock<ISingleViewApplicationLifetime>();
        mock.SetupProperty(x => x.MainView, view);
        return mock.Object;
    }

    private static IActivityApplicationLifetime Activity()
    {
        var mock = new Mock<IActivityApplicationLifetime>();
        mock.SetupProperty(x => x.MainViewFactory);
        return mock.Object;
    }

    private sealed class InAppBootstrapper : Bootstrapper<PageViewModel>
    {
        protected override void ConfigureServices(IServiceCollection services) => services.UseInAppWindowService();
    }

    private static Mock<IClassicDesktopStyleApplicationLifetime> Desktop()
    {
        var desktop = new Mock<IClassicDesktopStyleApplicationLifetime>();
        desktop.SetupProperty(x => x.MainWindow);
        desktop.SetupProperty(x => x.ShutdownMode, ShutdownMode.OnExplicitShutdown);
        return desktop;
    }

    [AvaloniaTest]
    public async Task SingleViewUsesTheSameServiceAndRestoresPreviousScreenAndDispatcher()
    {
        var previous = Execute.Dispatcher;
        var lifetime = Single(new UserControl());
        var original = lifetime.MainView;
        var app = new Application { ApplicationLifetime = lifetime };
        var bootstrapper = new Bootstrapper<PageViewModel>();
        await bootstrapper.StartAsync(app);
        var services = bootstrapper.Services;
        var root = services.GetRequiredService<PageViewModel>();
        var screens = services.GetRequiredService<IInAppWindowService>();
        var views = services.GetRequiredService<IViewManager>();
        var next = new PageViewModel { Allow = false };
        try
        {
            Assert.That(screens, Is.SameAs(services.GetRequiredService<IWindowService>()));
            Assert.That(views.GetView(root), Is.InstanceOf<PageView>());
            Assert.That(lifetime.MainView, Is.Not.SameAs(original));
            Assert.That(await screens.GoBackAsync(), Is.False);
            Assert.That(await root.RequestCloseAsync(), Is.False);
            await screens.ShowWindowAsync(next, root);
            Assert.That(await root.RequestCloseAsync(), Is.False);
            Assert.That(next.IsActive && !root.IsActive, Is.True);
            Assert.That(await screens.GoBackAsync(), Is.False);
            Assert.That(next.IsActive, Is.True);
            next.Allow = true;
            Assert.That(await screens.GoBackAsync(), Is.True);
            Assert.That(root.IsActive, Is.True);
            Assert.That(views.GetView(next), Is.Null);
            Assert.That(next.Parent, Is.Null);
        }
        finally
        {
            next.Allow = true;
            await app.ShutdownGyedoAsync();
        }
        Assert.That(root.CloseCount, Is.EqualTo(1));
        Assert.That(Execute.Dispatcher, Is.SameAs(previous));
        Assert.That(lifetime.MainView, Is.SameAs(original));
    }

    [AvaloniaTest]
    public async Task ActivityRecreationRebuildsTheViewTreeAndPreservesModelsAndModalResult()
    {
        var lifetime = Activity();
        var app = new Application { ApplicationLifetime = lifetime };
        var bootstrapper = new Bootstrapper<PageViewModel>();
        await bootstrapper.StartAsync(app);
        var services = bootstrapper.Services;
        var root = services.GetRequiredService<PageViewModel>();
        var windows = services.GetRequiredService<IWindowService>();
        var views = services.GetRequiredService<IViewManager>();
        var dialog = new PageViewModel { DisplayName = "초안" };
        try
        {
            var first = lifetime.MainViewFactory();
            var originalRoot = views.GetView(root);
            var pending = windows.ShowDialogAsync(dialog, root);
            var originalDialog = views.GetView(dialog);
            var second = lifetime.MainViewFactory();
            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(views.GetView(root), Is.Not.SameAs(originalRoot));
            Assert.That(views.GetView(dialog), Is.Not.SameAs(originalDialog));
            Assert.That(views.GetView(dialog).DataContext, Is.SameAs(dialog));
            Assert.That(root.CloseCount, Is.Zero);
            Assert.That(pending.IsCompleted, Is.False);
            Assert.That(await dialog.RequestCloseAsync(true), Is.True);
            Assert.That(await pending.WaitAsync(Limit), Is.True);
            Assert.That(dialog.CloseCount, Is.EqualTo(1));
        }
        finally { await app.ShutdownGyedoAsync(); }
        Assert.That(lifetime.MainViewFactory, Is.Null);
    }

    [AvaloniaTest]
    public async Task DesktopShowsNativeAndInAppDialogsWithTheSameRootAndHonorsVeto()
    {
        var desktop = Desktop();
        var app = new Application { ApplicationLifetime = desktop.Object };
        var bootstrapper = new Bootstrapper<PageViewModel>();
        await bootstrapper.StartAsync(app);
        var services = bootstrapper.Services;
        var windows = services.GetRequiredService<IWindowService>();
        var inApp = services.GetRequiredService<IInAppWindowService>();
        var root = services.GetRequiredService<PageViewModel>();
        var views = services.GetRequiredService<IViewManager>();
        var main = desktop.Object.MainWindow;
        var modal = new PageViewModel { Allow = false };
        try
        {
            Assert.That(windows, Is.Not.SameAs(inApp));
            Assert.That(main.Content, Is.InstanceOf<PageView>());
            var native = new PageViewModel();
            var nativeResult = windows.ShowDialogAsync(native, root);
            var dialog = (Window)TopLevel.GetTopLevel(views.GetView(native));
            Assert.That(dialog.Owner, Is.SameAs(main));
            await native.RequestCloseAsync(true);
            Assert.That(await nativeResult.WaitAsync(Limit), Is.True);

            var content = main.Content;
            var result = inApp.ShowDialogAsync(modal, root);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Assert.That(TopLevel.GetTopLevel(views.GetView(modal)), Is.SameAs(main));
            Assert.That(main.Content, Is.SameAs(content));
            Assert.That(views.GetView(root).IsEffectivelyEnabled, Is.False);
            Assert.That(views.GetView(modal).IsEffectivelyEnabled, Is.True);
            main.Close();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Assert.That(main.IsVisible && modal.IsActive && root.IsActive, Is.True);
            Assert.That(result.IsCompleted, Is.False);
            modal.Allow = true;
            root.Allow = false;
            await app.ShutdownGyedoAsync();
            Assert.That(modal.CloseCount, Is.Zero);
            root.Allow = true;
            await app.ShutdownGyedoAsync();
            Assert.That(await result.WaitAsync(Limit), Is.Null);
            Assert.That(modal.CloseCount, Is.EqualTo(1));
            Assert.That(root.CloseCount, Is.EqualTo(1));
            desktop.Verify(x => x.Shutdown(0), Times.Once);
        }
        finally
        {
            modal.Allow = root.Allow = true;
            if (main.IsVisible) await app.ShutdownGyedoAsync();
        }
    }

    [AvaloniaTest]
    public async Task TwoDesktopWindowsKeepIndependentStacksAndOneShutdownVote()
    {
        var desktop = Desktop();
        var app = new Application { ApplicationLifetime = desktop.Object };
        var bootstrapper = new Bootstrapper<PageViewModel>();
        await bootstrapper.StartAsync(app);
        var services = bootstrapper.Services;
        var manager = services.GetRequiredService<IWindowManager>();
        var views = services.GetRequiredService<IViewManager>();
        var inApp = services.GetRequiredService<IInAppWindowService>();
        var first = services.GetRequiredService<PageViewModel>();
        var second = new PageViewModel();
        var vote = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstPage = new PageViewModel { Ask = () => vote.Task };
        var secondPage = new PageViewModel();
        try
        {
            await manager.ShowWindowAsync(second);
            await inApp.ShowWindowAsync(firstPage, first);
            await inApp.ShowWindowAsync(secondPage, second);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            var other = TopLevel.GetTopLevel(views.GetView(second));
            Assert.That(other, Is.Not.SameAs(desktop.Object.MainWindow));
            Assert.That(TopLevel.GetTopLevel(views.GetView(firstPage)), Is.SameAs(desktop.Object.MainWindow));
            Assert.That(TopLevel.GetTopLevel(views.GetView(secondPage)), Is.SameAs(other));

            var shutdown = app.ShutdownGyedoAsync();
            Assert.That(firstPage.Guards, Is.EqualTo(1));
            Assert.That(app.ShutdownGyedoAsync(), Is.SameAs(shutdown));
            var individual = firstPage.RequestCloseAsync();
            vote.SetResult(false);
            await shutdown.WaitAsync(Limit);
            Assert.That(await individual, Is.False);
            Assert.That(secondPage.IsActive && firstPage.IsActive, Is.True);
            Assert.That(first.CloseCount + firstPage.CloseCount + second.CloseCount + secondPage.CloseCount, Is.Zero);

            firstPage.Ask = null;
            await app.ShutdownGyedoAsync();
            foreach (var screen in new[] { first, firstPage, second, secondPage })
            {
                Assert.That(screen.CloseCount, Is.EqualTo(1));
                Assert.That(screen.Parent, Is.Null);
                Assert.That(views.GetView(screen), Is.Null);
            }
            desktop.Verify(x => x.Shutdown(0), Times.Once);
        }
        finally
        {
            vote.TrySetResult(true);
            firstPage.Ask = null;
            if (first.CloseCount == 0) await app.ShutdownGyedoAsync().WaitAsync(Limit);
        }
    }

    [AvaloniaTest]
    public async Task ActivityCanRecreateAConfirmationWhileTheOriginalCallerAwaitsItsResult()
    {
        var activity = Activity();
        var app = new Application { ApplicationLifetime = activity };
        var bootstrapper = new Bootstrapper<PageViewModel>();
        await bootstrapper.StartAsync(app);
        var service = bootstrapper.Services.GetRequiredService<IInAppWindowService>();
        var window = new Window();
        try
        {
            var result = service.ConfirmAsync("Save?", "Files", "Save", "Discard");
            window.Content = activity.MainViewFactory();
            window.Show();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            var first = window.GetVisualDescendants().OfType<Button>().Single(x => Equals(x.Content, "Save"));
            window.Content = activity.MainViewFactory();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            var second = window.GetVisualDescendants().OfType<Button>().Single(x => Equals(x.Content, "Save"));
            Assert.That(second, Is.Not.SameAs(first));
            second.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(await result.WaitAsync(Limit), Is.True);
            Assert.That(await service.GoBackAsync(), Is.False);
        }
        finally
        {
            window.Close();
            await app.ShutdownGyedoAsync().WaitAsync(Limit);
        }
    }

    [AvaloniaTest]
    public async Task DesktopCanUseInAppByDefaultAndBackWaitsForDeferredClose()
    {
        var desktop = Desktop();
        var app = new Application { ApplicationLifetime = desktop.Object };
        var bootstrapper = new InAppBootstrapper();
        await bootstrapper.StartAsync(app);
        var services = bootstrapper.Services;
        var screens = services.GetRequiredService<IInAppWindowService>();
        var root = services.GetRequiredService<PageViewModel>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var next = new PageViewModel { Cleanup = gate.Task };
        try
        {
            Assert.That(services.GetRequiredService<IWindowService>(), Is.SameAs(screens));
            await screens.ShowWindowAsync(next);
            var back = screens.GoBackAsync();
            Assert.That(back.IsCompleted, Is.False);
            Assert.That(screens.GoBackAsync(), Is.SameAs(back));
            gate.SetResult();
            Assert.That(await back.WaitAsync(Limit), Is.True);
            Assert.That(root.IsActive, Is.True);
            Assert.That(next.CloseCount, Is.EqualTo(1));
            Assert.That(next.Guards, Is.EqualTo(1));
        }
        finally
        {
            gate.TrySetResult();
            await app.ShutdownGyedoAsync();
        }
    }

    [AvaloniaTest]
    public async Task NestedConfirmUsesRealButtonsAndRestoresDialogOnVeto()
    {
        var single = Single();
        var app = new Application { ApplicationLifetime = single };
        var b = new Bootstrapper<PageViewModel>();
        await b.StartAsync(app);
        var windows = b.Services.GetRequiredService<IWindowService>();
        var screen = new PageViewModel { Ask = () => windows.ConfirmAsync("Discard?", "Confirm", "Yes", "No") };
        var host = new Window { Content = single.MainView };
        try
        {
            host.Show();
            var result = windows.ShowDialogAsync(screen);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            foreach (string answer in new[] { "No", "Yes" })
            {
                var closing = screen.RequestCloseAsync(false);
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                var button = host.GetVisualDescendants().OfType<Button>().Single(x => Equals(x.Content, answer));
                Assert.That(button.IsEffectivelyEnabled, Is.True);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.That(await closing.WaitAsync(Limit), Is.EqualTo(answer == "Yes"));
                Assert.That(result.IsCompleted, Is.EqualTo(answer == "Yes"));
            }
            Assert.That(await result.WaitAsync(Limit), Is.False);
        }
        finally
        {
            screen.Ask = null;
            host.Close();
            await app.ShutdownGyedoAsync().WaitAsync(Limit);
        }
    }

    [AvaloniaTest]
    public async Task ActivityFactoryIsReadyBeforeAsyncStartupAndNewViewsReplaceActiveAndPendingPages()
    {
        var activity = Activity();
        var app = new Application { ApplicationLifetime = activity };
        var builder = Host.CreateApplicationBuilder();
        var service = new DelayedService();
        builder.Services.AddHostedService(_ => service);
        var host = builder.ConfigureGyedo(app).Build();
        var views = host.Services.GetRequiredService<IViewManager>();
        var windows = host.Services.GetRequiredService<IInAppWindowService>();
        var root = new PageViewModel();
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var next = new PageViewModel { Activation = barrier.Task };
        var starting = app.StartGyedoAsync(host, () => windows.ShowWindowAsync(root));
        try
        {
            var first = activity.MainViewFactory();
            Assert.That(starting.IsCompleted, Is.False);
            service.Ready.SetResult();
            await starting.WaitAsync(Limit);
            var opening = windows.ShowWindowAsync(next);
            var previous = views.GetView(next);
            Assert.That(previous, Is.Not.Null);
            var second = activity.MainViewFactory();
            barrier.SetResult();
            await opening.WaitAsync(Limit);
            Assert.That(views.GetView(next), Is.Not.SameAs(previous));
            Assert.That(views.GetView(next).DataContext, Is.SameAs(next));
            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(await windows.GoBackAsync(), Is.True);
            Assert.That(root.IsActive, Is.True);
        }
        finally
        {
            service.Ready.TrySetResult();
            barrier.TrySetResult();
            await app.ShutdownGyedoAsync().WaitAsync(Limit);
        }
    }

    private sealed class DelayedService : IHostedService
    {
        public TaskCompletionSource Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task StartAsync(CancellationToken token) => this.Ready.Task.WaitAsync(token);
        public Task StopAsync(CancellationToken token) => Task.CompletedTask;
    }

    [AvaloniaTest]
    public async Task BackRequestOnActivityChecksGuardAndLeavesTheRootForThePlatform()
    {
        var activity = Activity();
        var app = new Application { ApplicationLifetime = activity };
        var b = new Bootstrapper<PageViewModel>();
        await b.StartAsync(app);
        var root = b.Services.GetRequiredService<PageViewModel>();
        var inApp = b.Services.GetRequiredService<IInAppWindowService>();
        var page = new PageViewModel { Allow = false };
        var window = new Window { Content = activity.MainViewFactory() };
        bool Back()
        {
            var request = new RoutedEventArgs(TopLevel.BackRequestedEvent);
            window.RaiseEvent(request);
            return request.Handled;
        }
        try
        {
            window.Show();
            Assert.That(Back(), Is.False);
            await inApp.ShowWindowAsync(page);
            Assert.That(Back(), Is.True);
            Assert.That(page.IsActive, Is.True);
            page.Allow = true;
            Assert.That(Back(), Is.True);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Assert.That(root.IsActive, Is.True);
            Assert.That(page.CloseCount, Is.EqualTo(1));
            Assert.That(Back(), Is.False);
        }
        finally
        {
            page.Allow = true;
            window.Close();
            await app.ShutdownGyedoAsync();
        }
    }

    [AvaloniaTest]
    public async Task InvalidOrDuplicateNavigationCannotReplaceTheCurrentScreen()
    {
        var app = new Application { ApplicationLifetime = Single() };
        var b = new Bootstrapper<PageViewModel>();
        await b.StartAsync(app);
        var screen = b.Services.GetRequiredService<PageViewModel>();
        var windows = b.Services.GetRequiredService<IWindowService>();
        var views = b.Services.GetRequiredService<IViewManager>();
        var initial = views.GetView(screen);
        try
        {
            Assert.ThrowsAsync<InvalidOperationException>(() => windows.ShowWindowAsync(screen));
            Assert.ThrowsAsync<InvalidOperationException>(() => windows.ShowDialogAsync(new PageViewModel(), new object()));
            var invalid = new EditorViewModel();
            Assert.ThrowsAsync<GyedoInvalidViewTypeException>(() => windows.ShowWindowAsync(invalid));
            Assert.That(views.GetView(invalid), Is.Null);
            Assert.That(views.GetView(screen), Is.SameAs(initial));
            Assert.That(screen.IsActive, Is.True);
        }
        finally { await app.ShutdownGyedoAsync(); }
    }

    [AvaloniaTest]
    public async Task ExternalHostAttachesSingleViewAndSupportsCancellationRollback()
    {
        var single = Single();
        var app = new Application { ApplicationLifetime = single };
        var builder = Host.CreateApplicationBuilder();
        builder.ConfigureGyedo(app);
        var host = builder.Build();
        var screens = host.Services.GetRequiredService<IInAppWindowService>();
        var root = new PageViewModel();
        await app.StartGyedoAsync(host, () => screens.ShowWindowAsync(root));
        try
        {
            var invalid = new PageViewModel { Fail = true };
            Assert.ThrowsAsync<InvalidOperationException>(() => screens.ShowWindowAsync(invalid));
            Assert.That(invalid.Parent, Is.Null);
            Assert.That(root.IsActive, Is.True);
            Assert.That(await screens.GoBackAsync(), Is.False);
        }
        finally { await app.ShutdownGyedoAsync(); }
        Assert.That(single.MainView, Is.Null);
    }
}

public sealed class PageView : UserControl { }

public sealed class PageViewModel : Screen
{
    public bool Allow { get; set; } = true;
    public bool Fail { get; init; }
    public int CloseCount { get; private set; }
    public int Guards { get; private set; }
    public Task Activation { get; init; } = Task.CompletedTask;
    public Task Cleanup { get; init; } = Task.CompletedTask;
    public Func<Task<bool>> Ask { get; set; }

    public override Task<bool> CanCloseAsync()
    {
        this.Guards++;
        return this.Ask?.Invoke() ?? Task.FromResult(this.Allow);
    }

    protected override Task OnActivatedAsync(CancellationToken token) =>
        this.Fail ? Task.FromException(new InvalidOperationException("load failed")) : this.Activation.WaitAsync(token);

    protected override Task OnClosedAsync()
    {
        this.CloseCount++;
        return this.Cleanup;
    }
}
