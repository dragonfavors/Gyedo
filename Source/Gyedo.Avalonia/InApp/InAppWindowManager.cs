using Avalonia.Controls;
using Avalonia.Threading;

namespace Gyedo.Avalonia;

/// <summary>단일 화면 또는 한 데스크톱 창 안의 페이지와 모달 화면을 관리합니다.</summary>
internal sealed class InAppWindowManager(IViewManager views, object desktopRoot = null)
    : WindowManagerBase<InAppWindowManager.Page>, IWindowManager, IInAppWindowService
{
    internal sealed class Page(object model, bool dialog)
    {
        public object Model { get; } = model;
        public bool Dialog { get; } = dialog;
        public TaskCompletionSource<bool?> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Control View { get; set; }
        public Control Layer { get; set; }
    }

    // 이 목록에는 실제로 표시한 화면만 들어갑니다. 활성화 중인 화면은 기반 클래스가 추적합니다.
    private readonly List<Page> pages = [];
    private InAppHost host;
    private bool embedded;
    private bool navigating;
    internal bool CanGoBack => this.pages.Count > (this.embedded ? 0 : 1);
    private object Current => this.pages.LastOrDefault()?.Model ?? desktopRoot;

    public Control CreateHost()
    {
        Dispatcher.UIThread.VerifyAccess();
        if (this.host != null)
        {
            this.DetachHost();
            views.ReleaseViews();
            // 아직 활성화 중인 화면도 이전 Activity의 View를 가질 수 있습니다.
            foreach (var page in this.Windows) page.View = this.CreateView(page.Model);
        }
        this.host = new InAppHost(this);
        foreach (var page in this.pages) this.host.Push(page);
        return this.host;
    }

    public void DetachHost()
    {
        this.host?.Disconnect();
        this.host = null;
    }

    internal InAppHost AttachTo(Window root)
    {
        this.embedded = true;
        return this.host = new InAppHost(this, root);
    }

    public Task<bool> GoBackAsync()
    {
        Dispatcher.UIThread.VerifyAccess();
        return this.CanGoBack ? this.RequestCloseAsync(this.pages[^1]) : Task.FromResult(false);
    }

    private Control CreateView(object model)
    {
        var view = model is InAppPrompt prompt ? prompt.CreateContent() : views.CreateViewForModel(model);
        if (view is Window)
            throw new GyedoInvalidViewTypeException("앱 내부에 표시할 View에는 Window 대신 UserControl을 사용하세요.");
        if (view.Parent != null || TopLevel.GetTopLevel(view) != null)
            throw new InvalidOperationException("이미 다른 화면에 연결된 View입니다.");
        views.BindViewToModel(view, model);
        return view;
    }

    protected override WindowSession CreateSession(object model, bool isDialog, object owner)
    {
        var page = new Page(model, isDialog) { View = this.CreateView(model) };
        return new PageSession(this, page);
    }

    protected override async Task<Page> CreateWindowAsync(object model, bool isDialog, object owner)
    {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(model);
        if (owner != null && !ReferenceEquals(owner, desktopRoot) && !this.pages.Any(p => ReferenceEquals(p.Model, owner)))
            throw new InvalidOperationException("소유 화면이 열려 있지 않습니다.");
        if (this.Windows.Any(p => ReferenceEquals(p.Model, model)) || ReferenceEquals(model, desktopRoot))
            throw new InvalidOperationException("이미 열려 있는 화면입니다.");
        if (isDialog && !this.embedded && this.Current == null)
            throw new InvalidOperationException("대화상자를 열려면 먼저 루트 화면을 표시하세요.");
        if (!isDialog && this.pages.LastOrDefault()?.Dialog == true)
            throw new InvalidOperationException("대화상자를 닫은 뒤 화면을 전환하세요.");

        if (isDialog) return await base.CreateWindowAsync(model, true, owner);
        if (this.navigating)
            throw new InvalidOperationException("이전 페이지의 활성화가 끝난 뒤 이동하세요.");
        this.navigating = true;
        var previous = this.Current;
        try
        {
            if (previous != null) await ScreenExtensions.TryDeactivateAsync(previous);
            return await base.CreateWindowAsync(model, false, owner);
        }
        catch
        {
            if (previous != null && !this.IsClosingAll && ReferenceEquals(previous, this.Current))
                await ScreenExtensions.TryActivateAsync(previous);
            throw;
        }
        finally { this.navigating = false; }
    }

    protected override void ShowWindow(Page page, Page owner)
    {
        this.pages.Add(page);
        this.host?.Push(page);
    }

    protected override Task<bool?> ShowModalAsync(Page page, Page owner)
    {
        this.ShowWindow(page, owner);
        return page.Result.Task;
    }

    public async Task ShowMessageBoxAsync(string message, string title = "") =>
        await this.ShowDialogAsync(new InAppPrompt(message, title, "확인", null));

    public async Task<bool> ConfirmAsync(string message, string title = "", string accept = "확인", string cancel = "취소") =>
        await this.ShowDialogAsync(new InAppPrompt(message, title, accept, cancel)) == true;

    private sealed class PageSession(InAppWindowManager manager, Page page)
        : WindowSession(page, page.Model, new ApplicationDispatcher())
    {
        private bool attached;
        private bool resume;

        // 뒤로 갈 곳이 없는 첫 화면은 앱 전체를 종료할 때만 제거합니다.
        protected override bool CanCloseIndividually =>
            !manager.pages.Contains(this.Window) || (manager.CanGoBack && manager.pages[^1] == this.Window);

        protected override void Subscribe() => this.attached = true;
        protected override void Unsubscribe() => this.attached = false;

        protected override void CloseWindow(bool? result)
        {
            var current = manager.pages.LastOrDefault() == this.Window;
            if (manager.pages.Remove(this.Window))
            {
                this.resume = current && !this.Window.Dialog;
                manager.host?.Remove(this.Window);
            }

            if (this.attached) this.OnClosed(this.Window, EventArgs.Empty);
            this.Window.Result.TrySetResult(result);
        }

        protected override Task AfterCloseAsync(bool batchClosing) =>
            this.resume && !batchClosing && manager.Current is { } previous
                ? ScreenExtensions.TryActivateAsync(previous)
                : Task.CompletedTask;
    }
}
