using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace Gyedo.Avalonia;

/// <summary>데스크톱에서는 표시 중인 창마다 독립된 화면 스택을 사용합니다.</summary>
internal sealed class DesktopInAppWindowService(IClassicDesktopStyleApplicationLifetime desktop,
    IViewManager views, IWindowManager windows) : IInAppWindowService
{
    private Window Resolve(object owner)
    {
        Dispatcher.UIThread.VerifyAccess();
        if (owner != null)
            return views.GetView(owner) is { } control && TopLevel.GetTopLevel(control) is Window { IsVisible: true } window
                ? window : throw new InvalidOperationException("소유 화면이 열린 창에 연결되어 있지 않습니다.");

        return desktop.Windows?.LastOrDefault(x => x.IsActive) ?? desktop.MainWindow;
    }

    private static readonly ConditionalWeakTable<Window, InAppWindowManager> stacks = new();

    internal static InAppWindowManager Find(Window window) =>
        window != null && stacks.TryGetValue(window, out var manager) ? manager : null;

    private InAppWindowManager GetStack(Window window)
    {
        if (window == null) throw new InvalidOperationException("먼저 루트 창을 표시하세요.");
        if (Find(window) is { } existing) return existing;

        // 기존 창의 Content와 바인딩을 유지한 채 Avalonia의 오버레이 계층에만 추가합니다.
        var overlay = OverlayLayer.GetOverlayLayer(window.Presenter ?? (Control)window)
            ?? throw new InvalidOperationException("창의 컨트롤 템플릿에서 OverlayLayer를 찾을 수 없습니다.");
        var manager = new InAppWindowManager(views, window.DataContext);
        var host = manager.AttachTo(window);
        void Resize(object sender, SizeChangedEventArgs args)
        {
            host.Width = args.NewSize.Width;
            host.Height = args.NewSize.Height;
        }

        void Detach(object sender, EventArgs args)
        {
            window.Closed -= Detach;
            overlay.SizeChanged -= Resize;
            overlay.Children.Remove(host);
            manager.DetachHost();
            stacks.Remove(window);
        }

        host.Width = overlay.Bounds.Width;
        host.Height = overlay.Bounds.Height;
        overlay.SizeChanged += Resize;
        overlay.Children.Add(host);
        window.Closed += Detach;
        stacks.Add(window, manager);
        return manager;
    }

    public Task ShowWindowAsync(object viewModel, object ownerViewModel = null)
    {
        var window = this.Resolve(ownerViewModel);
        // 기본 서비스를 InApp으로 바꾼 경우에도 첫 데스크톱 창은 필요합니다.
        return window == null ? windows.ShowWindowAsync(viewModel)
            : this.GetStack(window).ShowWindowAsync(viewModel);
    }

    public Task<bool?> ShowDialogAsync(object viewModel, object ownerViewModel = null) =>
        this.GetStack(this.Resolve(ownerViewModel)).ShowDialogAsync(viewModel);

    public Task ShowMessageBoxAsync(string message, string title = "") =>
        this.GetStack(this.Resolve(null)).ShowMessageBoxAsync(message, title);

    public Task<bool> ConfirmAsync(string message, string title = "", string accept = "확인", string cancel = "취소") =>
        this.GetStack(this.Resolve(null)).ConfirmAsync(message, title, accept, cancel);

    public Task<bool> GoBackAsync() =>
        Find(this.Resolve(null))?.GoBackAsync() ?? Task.FromResult(false);
}
