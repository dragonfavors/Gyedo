using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Gyedo.Logging;

namespace Gyedo.Avalonia;

public interface IWindowManager : IWindowService
{
    Task<bool> CloseAllAsync();
}

/// <summary>데스크톱 창, 모달 대화상자 및 Screen의 수명주기를 연결합니다.</summary>
public sealed class WindowManager(IViewManager views, IClassicDesktopStyleApplicationLifetime desktop = null) : IWindowManager
{
    private readonly List<WindowSession> sessions = new();

    public async Task ShowWindowAsync(object viewModel, object ownerViewModel = null)
    {
        Window owner = ownerViewModel == null ? null : this.FindOwner(ownerViewModel);
        Window window = await this.PrepareAsync(viewModel);
        try
        {
            if (owner == null)
            {
                if (desktop != null && desktop.MainWindow == null) desktop.MainWindow = window;
                window.Show();
            }
            else window.Show(owner);
        }
        catch
        {
            await this.AbortAsync(window);
            throw;
        }
    }

    public async Task<bool?> ShowDialogAsync(object viewModel, object ownerViewModel = null)
    {
        Window owner = this.FindOwner(ownerViewModel);
        Window window = await this.PrepareAsync(viewModel);
        try { return await window.ShowDialog<bool?>(owner); }
        catch
        {
            await this.AbortAsync(window);
            throw;
        }
    }

    private Window FindOwner(object model)
    {
        if (model != null) return views.GetView(model) is Window { IsVisible: true } owner
            ? owner : throw new InvalidOperationException("소유 화면이 열린 창에 연결되어 있지 않습니다.");
        return this.sessions.LastOrDefault(x => x.Window.IsActive)?.Window
            ?? this.sessions.LastOrDefault(x => x.Window.IsVisible)?.Window
            ?? desktop?.MainWindow
            ?? throw new InvalidOperationException("대화상자를 열려면 소유 창이 필요합니다.");
    }

    private async Task<Window> PrepareAsync(object model)
    {
        Dispatcher.UIThread.VerifyAccess();
        if (views.CreateAndBindViewForModelIfNecessary(model) is not Window window)
            throw new GyedoInvalidViewTypeException("창으로 표시할 View는 Avalonia Window여야 합니다.");
        if (this.sessions.Any(x => x.Window == window))
            throw new InvalidOperationException("이미 열린 창입니다.");
        if (model is IHaveDisplayName && !window.IsSet(Window.TitleProperty))
            window.Bind(Window.TitleProperty, new Binding(nameof(IHaveDisplayName.DisplayName)) { Source = model });

        var session = new WindowSession(window, model, this.sessions);
        this.sessions.Add(session);
        try { await ScreenExtensions.TryActivateAsync(model); }
        catch
        {
            await this.AbortAsync(window);
            throw;
        }
        return window;
    }

    private async Task AbortAsync(Window window)
    {
        WindowSession session = this.sessions.Find(item => item.Window == window);
        if (session != null) await session.CloseAsync(null, checkGuard: false);
    }

    public async Task<bool> CloseAllAsync()
    {
        var snapshot = this.sessions.AsEnumerable().Reverse().ToArray();
        foreach (WindowSession session in snapshot)
            if (!await session.CanCloseAsync()) return false;
        foreach (WindowSession session in snapshot)
            if (!await session.CloseAsync(null, checkGuard: false)) return false;
        return true;
    }

    public Task ShowMessageBoxAsync(string message, string title = "") =>
        this.PromptAsync(message, title, "확인", null);

    public Task<bool> ConfirmAsync(string message, string title = "", string accept = "확인", string cancel = "취소") =>
        this.PromptAsync(message, title, accept, cancel);

    private async Task<bool> PromptAsync(string message, string title, string accept, string cancel)
    {
        Window owner = this.FindOwner(null);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var prompt = new Window
        {
            Title = title, Width = 380, CanResize = false, SizeToContent = SizeToContent.Height,
            ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(24), Spacing = 24,
                Children =
                {
                    new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                    buttons
                }
            }
        };
        var yes = new Button { Content = accept, IsDefault = cancel == null };
        yes.Click += (_, _) => prompt.Close(true);
        buttons.Children.Add(yes);
        if (cancel != null)
        {
            var no = new Button { Content = cancel, IsDefault = true, IsCancel = true };
            no.Click += (_, _) => prompt.Close(false);
            buttons.Children.Add(no);
        }
        return await prompt.ShowDialog<bool>(owner);
    }

    private sealed class WindowSession : IChildDelegate
    {
        private readonly object model;
        private readonly List<WindowSession> sessions;
        private Task<bool> closing;
        private bool allowClose;
        private bool closed;
        public Window Window { get; }

        internal WindowSession(Window window, object model, List<WindowSession> sessions)
        {
            this.Window = window;
            this.model = model;
            this.sessions = sessions;
            if (model is IChild child) child.Parent = this;
            window.Closing += this.OnClosing;
            window.Closed += this.OnClosed;
            window.PropertyChanged += this.OnWindowStateChanged;
        }

        private async void OnWindowStateChanged(object sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property != Window.WindowStateProperty || this.allowClose || this.closed) return;
            try
            {
                if (this.Window.WindowState == WindowState.Minimized) await ScreenExtensions.TryDeactivateAsync(this.model);
                else await ScreenExtensions.TryActivateAsync(this.model);
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { LogManager.GetLogger(typeof(WindowManager)).Error(error); }
        }

        internal Task<bool> CanCloseAsync() =>
            this.model is IGuardClose guard ? guard.CanCloseAsync() : Task.FromResult(true);

        public Task<bool> CloseItemAsync(object item, bool? dialogResult = null) =>
            ReferenceEquals(this.model, item) ? this.CloseAsync(dialogResult) : Task.FromResult(false);

        internal Task<bool> CloseAsync(bool? result, bool checkGuard = true)
        {
            if (this.closed) return Task.FromResult(true);
            if (this.closing is { IsCompleted: false }) return this.closing;
            return this.closing = this.CloseCoreAsync(result, checkGuard);
        }

        private async Task<bool> CloseCoreAsync(bool? result, bool checkGuard)
        {
            // 네이티브 Closing 이벤트가 끝난 뒤 재진입 없이 한 번만 닫습니다.
            await Dispatcher.UIThread.InvokeAsync(() => { });
            if (checkGuard && !await this.CanCloseAsync()) return false;
            await ScreenExtensions.TryCloseAsync(this.model);
            if (!this.closed)
            {
                this.allowClose = true;
                this.Window.Close(result);
            }
            return this.closed;
        }

        private async void OnClosing(object sender, WindowClosingEventArgs e)
        {
            if (this.allowClose || e.Cancel) return;
            e.Cancel = true;
            try { await this.CloseAsync(null); }
            catch (Exception error) { LogManager.GetLogger(typeof(WindowManager)).Error(error); }
        }

        private async void OnClosed(object sender, EventArgs e)
        {
            this.closed = true;
            this.sessions.Remove(this);
            this.Window.Closing -= this.OnClosing;
            this.Window.Closed -= this.OnClosed;
            this.Window.PropertyChanged -= this.OnWindowStateChanged;
            if (this.model is IChild child && ReferenceEquals(child.Parent, this)) child.Parent = null;
            if (this.allowClose) return;
            try { await ScreenExtensions.TryCloseAsync(this.model); }
            catch (Exception error) { LogManager.GetLogger(typeof(WindowManager)).Error(error); }
        }
    }
}
