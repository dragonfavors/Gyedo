using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using NUnit.Framework;

[assembly: AvaloniaTestApplication(typeof(Gyedo.Avalonia.Tests.TestApp))]

namespace Gyedo.Avalonia.Tests;

public sealed class TestApp : Application
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApp>().UseHeadless(new());
    public override void Initialize() => this.Styles.Add(new FluentTheme());
}

[TestFixture, NonParallelizable]
public class AdapterTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static ViewManager CreateViews() => new(new ViewManagerConfig
    {
        ViewFactory = Activator.CreateInstance,
        ViewAssemblies = [typeof(AdapterTests).Assembly]
    });

    [AvaloniaTest]
    public async Task ContentFollowsModelAndReleasesTheViewOnClose()
    {
        var views = CreateViews();
        var panel = new ContentControl();
        var window = new Window { Content = panel };
        var screen = new NoteViewModel();
        View.SetModel(panel, screen);
        View.SetManager(window, views);
        try
        {
            window.Show();
            await screen.Loaded.Task.WaitAsync(Timeout);
            var first = (NoteView)panel.Content;
            Assert.That(first.DataContext, Is.SameAs(screen));
            Assert.That(screen.IsActive, Is.False);
            View.SetModel(panel, null);
            Assert.That(panel.Content, Is.Null);
            View.SetModel(panel, screen);
            Assert.That(panel.Content, Is.SameAs(first));
            await screen.CloseAsync();
            Assert.That(views.GetView(screen), Is.Null);
            Assert.That(views.CreateAndBindViewForModelIfNecessary(screen), Is.Not.SameAs(first));
        }
        finally { window.Close(); }
    }

    [AvaloniaTest]
    public void OrdinaryModelsHaveIndependentViews()
    {
        var model = new PlainViewModel();
        var views = CreateViews();
        var first = views.CreateAndBindViewForModelIfNecessary(model);
        var second = views.CreateAndBindViewForModelIfNecessary(model);
        Assert.That(second, Is.Not.SameAs(first));
        Assert.That(first.DataContext, Is.SameAs(second.DataContext));
        Assert.That(views.GetView(model), Is.Null);
    }

    [AvaloniaTest]
    public async Task MinimizingAndRestoringReusesTheActiveScreenAndWindow()
    {
        var views = CreateViews();
        var manager = new WindowManager(views);
        var model = new EditorViewModel();
        await manager.ShowWindowAsync(model);
        var window = (Window)views.GetView(model);
        var deactivated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var restored = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        model.Deactivated += (_, _) => deactivated.TrySetResult();
        model.Activated += (_, _) => restored.TrySetResult();
        try
        {
            window.WindowState = WindowState.Minimized;
            await deactivated.Task.WaitAsync(Timeout);
            Assert.That(model.IsActive, Is.False);
            window.WindowState = WindowState.Normal;
            await restored.Task.WaitAsync(Timeout);
            Assert.That(model.IsActive, Is.True);
            Assert.That(views.GetView(model), Is.SameAs(window));
            Assert.That(model.CloseCount, Is.Zero);
        }
        finally { await manager.CloseAllAsync(); }
        Assert.That(model.CloseCount, Is.EqualTo(1));
    }

    [AvaloniaTest]
    public async Task NativeCloseCanBeRejectedAndThenWaitsForCleanup()
    {
        var views = CreateViews();
        var manager = new WindowManager(views);
        var model = new EditorViewModel { AllowClose = false };
        await manager.ShowWindowAsync(model);
        var window = (Window)views.GetView(model);
        Assert.That(window.IsVisible, Is.True);
        Assert.That(model.IsActive, Is.True);
        window.Close();
        await model.GuardEntered.Task.WaitAsync(Timeout);
        Assert.That(window.IsVisible, Is.True);
        Assert.That(model.ScreenState, Is.EqualTo(ScreenState.Active));
        model.AllowClose = true;
        model.DelayClose = true;
        window.Close();
        await model.CleanupEntered.Task.WaitAsync(Timeout);
        Assert.That(window.IsVisible, Is.True);
        Assert.That(views.GetView(model), Is.Null);
        var request = model.RequestCloseAsync();
        model.Release.TrySetResult();
        Assert.That(await request.WaitAsync(Timeout), Is.True);
        Assert.That(window.IsVisible, Is.False);
        Assert.That(model.Parent, Is.Null);
        Assert.That(model.CloseCount, Is.EqualTo(1));
    }

    [AvaloniaTest]
    public async Task CloseDuringActivationCancelsBeforeShowingAndWaitsForCleanup()
    {
        var views = CreateViews();
        var manager = new WindowManager(views);
        var model = new EditorViewModel { DelayClose = true, DelayActivation = true };
        Task opening = manager.ShowWindowAsync(model);
        await model.ActivationEntered.Task.WaitAsync(Timeout);
        var window = (Window)views.GetView(model);
        Task<bool> closing = model.RequestCloseAsync();
        await model.CleanupEntered.Task.WaitAsync(Timeout);
        Assert.That(window.IsVisible, Is.False);
        Assert.That(closing.IsCompleted, Is.False);
        model.Release.TrySetResult();
        Assert.That(await closing.WaitAsync(Timeout), Is.True);
        try { await opening.WaitAsync(Timeout); }
        catch (OperationCanceledException) { }
        Assert.That(opening.IsCanceled, Is.True);
        Assert.That(model.Parent, Is.Null);
        Assert.That(views.GetView(model), Is.Null);
    }

    [AvaloniaTest]
    public async Task FailedCleanupDuringCancelledActivationReleasesTheUnshownWindow()
    {
        var views = CreateViews();
        var manager = new WindowManager(views);
        var model = new EditorViewModel { DelayClose = true, DelayActivation = true };
        Task opening = manager.ShowWindowAsync(model);
        await model.ActivationEntered.Task.WaitAsync(Timeout);
        var window = (Window)views.GetView(model);
        int closed = 0;
        window.Closed += (_, _) => closed++;
        Task<bool> closing = model.RequestCloseAsync();
        await model.CleanupEntered.Task.WaitAsync(Timeout);
        var error = new InvalidOperationException("화면 정리 실패");
        model.Release.SetException(error);
        try { await Task.WhenAll(opening, closing).WaitAsync(Timeout); }
        catch (InvalidOperationException actual) { Assert.That(actual, Is.SameAs(error)); }
        Assert.That(closing.IsFaulted, Is.True);
        Assert.That(model.Parent, Is.Null);
        Assert.That(views.GetView(model), Is.Null);
        Assert.That(closed, Is.EqualTo(1));
        Assert.That(await manager.CloseAllAsync(), Is.True);
        model.DelayClose = false;
        await model.CloseAsync();
    }

    [AvaloniaTest]
    public async Task MissingOwnerFailsBeforeCreatingOrActivatingTheWindow()
    {
        var views = CreateViews();
        var manager = new WindowManager(views);
        var screen = new EditorViewModel();
        var missingOwner = new EditorViewModel();
        Assert.ThrowsAsync<InvalidOperationException>(() => manager.ShowDialogAsync(screen));
        Assert.ThrowsAsync<InvalidOperationException>(() => manager.ShowWindowAsync(screen, missingOwner));
        Assert.That(screen.ActivationEntered.Task.IsCompleted, Is.False);
        Assert.That(screen.CloseCount, Is.Zero);
        Assert.That(screen.Parent, Is.Null);
        Assert.That(views.GetView(screen), Is.Null);
        Assert.That(await manager.CloseAllAsync(), Is.True);
    }

    [AvaloniaTest]
    public async Task ModalResultIsReturnedAfterOwnerAndChildAreConnected()
    {
        var views = CreateViews();
        var manager = new WindowManager(views);
        var owner = new EditorViewModel();
        await manager.ShowWindowAsync(owner);
        foreach (bool answer in new[] { true, false })
        {
            var dialog = new EditorViewModel();
            var result = manager.ShowDialogAsync(dialog, owner);
            await dialog.Loaded.Task.WaitAsync(Timeout);
            Assert.That(((Window)views.GetView(dialog)).Owner, Is.SameAs(views.GetView(owner)));
            Assert.That(result.IsCompleted, Is.False);
            await dialog.RequestCloseAsync(answer);
            Assert.That(await result.WaitAsync(Timeout), Is.EqualTo(answer));
            Assert.That(dialog.CloseCount, Is.EqualTo(1));
        }
        Assert.That(await manager.CloseAllAsync(), Is.True);
    }

    [AvaloniaTest]
    public async Task CloseAllChecksEveryGuardBeforeClosingAnyWindow()
    {
        var views = CreateViews();
        var manager = new WindowManager(views);
        var first = new EditorViewModel { AllowClose = false };
        var second = new EditorViewModel();
        await manager.ShowWindowAsync(first);
        await manager.ShowWindowAsync(second, first);
        var order = new List<string>();
        ((Window)views.GetView(first)).Closed += (_, _) => order.Add("owner");
        ((Window)views.GetView(second)).Closed += (_, _) => order.Add("child");
        Assert.That(await manager.CloseAllAsync(), Is.False);
        Assert.That(second.IsActive, Is.True);
        first.AllowClose = true;
        Assert.That(await manager.CloseAllAsync(), Is.True);
        Assert.That(first.CloseCount + second.CloseCount, Is.EqualTo(2));
        Assert.That(order, Is.EqualTo(new[] { "child", "owner" }));
    }

    [AvaloniaTest]
    public async Task DispatcherQueuesByPriorityAndAwaitsTheInnerTask()
    {
        var dispatcher = new ApplicationDispatcher();
        var calls = new List<DispatchPriority>();
        var tasks = Enum.GetValues<DispatchPriority>()
            .Select(priority => dispatcher.InvokeAsync(() => calls.Add(priority), priority)).ToArray();
        Assert.That(calls, Is.Empty);
        await Task.WhenAll(tasks).WaitAsync(Timeout);
        Assert.That(calls, Is.EqualTo(Enum.GetValues<DispatchPriority>().Reverse()));

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var value = dispatcher.InvokeAsync(async () =>
        {
            Assert.That(dispatcher.IsCurrent, Is.True);
            entered.SetResult();
            return await release.Task;
        });
        await entered.Task.WaitAsync(Timeout);
        Assert.That(value.IsCompleted, Is.False);
        release.SetResult(42);
        Assert.That(await value.WaitAsync(Timeout), Is.EqualTo(42));
    }

    [AvaloniaTest]
    public async Task AsyncDispatchPropagatesCallbackFailures()
    {
        var dispatcher = new ApplicationDispatcher();
        var error = new InvalidOperationException("실행 실패");
        Task failed = dispatcher.InvokeAsync(() => Task.FromException(error));
        Task missing = dispatcher.InvokeAsync((Func<Task>)(() => null));
        try { await Task.WhenAll(failed, missing).WaitAsync(Timeout); }
        catch (InvalidOperationException) { }
        Assert.That(failed.Exception?.InnerException, Is.SameAs(error));
        Assert.That(missing.Exception?.InnerException, Is.TypeOf<InvalidOperationException>());
    }

    [AvaloniaTest]
    public async Task CancelledDispatchNeverRunsTheCallback()
    {
        var dispatcher = new ApplicationDispatcher();
        bool called = false;
        using var cancel = new CancellationTokenSource();
        var work = dispatcher.InvokeAsync(() => { called = true; }, cancellationToken: cancel.Token);
        cancel.Cancel();
        try { await work.WaitAsync(Timeout); }
        catch (OperationCanceledException) { }
        Assert.That(work.IsCanceled, Is.True);
        Assert.That(called, Is.False);
    }

    [AvaloniaTest]
    public async Task FailedTabActivationRestoresTheOriginalSelection()
    {
        var conductor = new Conductor<Screen>.Collection.OneActive();
        var first = new Screen();
        var second = new UnavailableScreen();
        await conductor.ActivateItemAsync(first);
        await conductor.AddItemAsync(second);
        await conductor.ActivateAsync();
        var tabs = new TabControl { DataContext = conductor, ItemsSource = conductor.Items, SelectedItem = first };
        ConductorSelection.SetIsEnabled(tabs, true);
        var window = new Window { Content = tabs };
        try
        {
            window.Show();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            var restored = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            tabs.PropertyChanged += (_, change) =>
            {
                if (change.Property == Control.IsEnabledProperty && tabs.IsEnabled) restored.TrySetResult();
            };
            tabs.SelectedItem = second;
            Assert.That(tabs.IsEnabled, Is.False);
            second.Load.SetException(new InvalidOperationException("선택한 탭을 불러올 수 없습니다."));
            await restored.Task.WaitAsync(Timeout);
            Assert.That(tabs.SelectedItem, Is.SameAs(first));
            Assert.That(first.IsActive, Is.True);
        }
        finally
        {
            second.Load.TrySetCanceled();
            window.Close();
            await conductor.CloseAsync();
        }
    }

    private sealed class UnavailableScreen : Screen
    {
        public TaskCompletionSource Load { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override Task OnActivatedAsync(CancellationToken token) => this.Load.Task.WaitAsync(token);
    }
}

public class PlainViewModel { }
public class PlainView : UserControl { }
public class NoteView : UserControl { }
public class NoteViewModel : Screen
{
    public TaskCompletionSource Loaded { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected override Task OnViewLoadedAsync()
    {
        this.Loaded.TrySetResult();
        return Task.CompletedTask;
    }
}

public class EditorView : Window { }
public class EditorViewModel : NoteViewModel
{
    public bool AllowClose { get; set; } = true;
    public bool DelayClose { get; set; }
    public bool DelayActivation { get; set; }
    public TaskCompletionSource ActivationEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public int CloseCount { get; private set; }
    public TaskCompletionSource GuardEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource CleanupEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override Task<bool> CanCloseAsync()
    {
        this.GuardEntered.TrySetResult();
        return Task.FromResult(this.AllowClose);
    }

    protected override Task OnActivatedAsync(CancellationToken cancellationToken)
    {
        this.ActivationEntered.TrySetResult();
        return this.DelayActivation ? Task.Delay(System.Threading.Timeout.Infinite, cancellationToken) : Task.CompletedTask;
    }

    protected override Task OnClosedAsync()
    {
        this.CloseCount++;
        this.CleanupEntered.TrySetResult();
        return this.DelayClose ? this.Release.Task : Task.CompletedTask;
    }
}
