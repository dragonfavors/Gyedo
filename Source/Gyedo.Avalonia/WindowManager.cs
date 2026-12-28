using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Gyedo.Avalonia;

public interface IWindowManager : IWindowService, IWindowLifetime { }

/// <summary>데스크톱 창, 모달 대화상자 및 Screen의 수명주기를 연결합니다.</summary>
public sealed class WindowManager(IViewManager views, IClassicDesktopStyleApplicationLifetime desktop = null) : WindowManagerBase<Window>, IWindowManager
{
    protected override void ShowWindow(Window window, Window owner)
    {
        if (owner != null)
        {
            window.Show(owner);
            return;
        }

        if (desktop != null && desktop.MainWindow == null) desktop.MainWindow = window;
        window.Show();
    }

    protected override Task<bool?> ShowModalAsync(Window window, Window owner) =>
        window.ShowDialog<bool?>(owner);

    private Window FindOwner(object model)
    {
        if (model != null) return views.GetView(model) is Window { IsVisible: true } owner
            ? owner : throw new InvalidOperationException("소유 화면이 열린 창에 연결되어 있지 않습니다.");
        return this.Windows.LastOrDefault(x => x.IsActive)
            ?? this.Windows.LastOrDefault(x => x.IsVisible)
            ?? desktop?.MainWindow
            ?? throw new InvalidOperationException("대화상자를 열려면 소유 창이 필요합니다.");
    }

    protected override WindowSession CreateSession(object model, bool isDialog, object ownerViewModel)
    {
        Dispatcher.UIThread.VerifyAccess();
        var owner = isDialog || ownerViewModel != null ? this.FindOwner(ownerViewModel) : null;
        if (views.CreateAndBindViewForModelIfNecessary(model) is not Window window)
            throw new GyedoInvalidViewTypeException("창으로 표시할 View는 Avalonia Window여야 합니다.");
        if (model is IHaveDisplayName && !window.IsSet(Window.TitleProperty))
            window.Bind(Window.TitleProperty, new Binding(nameof(IHaveDisplayName.DisplayName)) { Source = model });

        return new AvaloniaSession(window, model, owner);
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

    private sealed class AvaloniaSession(Window window, object model, Window owner)
        : WindowSession(window, model, new ApplicationDispatcher(), owner)
    {
        protected override void Subscribe()
        {
            this.Window.Closing += this.OnClosing;
            this.Window.Closed += this.OnClosed;
            this.Window.PropertyChanged += this.OnWindowStateChanged;
        }

        protected override void Unsubscribe()
        {
            this.Window.Closing -= this.OnClosing;
            this.Window.Closed -= this.OnClosed;
            this.Window.PropertyChanged -= this.OnWindowStateChanged;
        }

        private void OnWindowStateChanged(object sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property == Window.WindowStateProperty)
                this.OnMinimizedChanged(this.Window.WindowState == WindowState.Minimized);
        }

        protected override void CloseWindow(bool? result) => this.Window.Close(result);
    }
}
