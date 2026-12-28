using Gyedo.Logging;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

namespace Gyedo;

/// <summary>UI 스레드에서 창의 등록, 화면 활성화와 비동기 종료 순서를 관리합니다.</summary>
public abstract class WindowManagerBase<TWindow> : IWindowLifetime where TWindow : class
{
    private readonly List<WindowSession> sessions = new();
    private Task<bool> closingAll;

    /// <summary>현재 관리하는 창을 열린 순서대로 열거합니다.</summary>
    protected IEnumerable<TWindow> Windows => this.sessions.Select(session => session.Window);

    /// <summary>플랫폼별 View 생성, 소유 창 설정과 이벤트 연결을 준비합니다.</summary>
    protected abstract WindowSession CreateSession(object viewModel, bool isDialog, object ownerViewModel);

    /// <summary>활성화가 끝난 일반 창을 표시합니다.</summary>
    protected abstract void ShowWindow(TWindow window, TWindow owner);

    /// <summary>모달 창을 표시하고 네이티브 결과가 반환될 때까지 기다립니다.</summary>
    protected abstract Task<bool?> ShowModalAsync(TWindow window, TWindow owner);

    /// <summary>창을 화면에 연결하고 활성화 완료를 기다립니다.</summary>
    protected virtual async Task<TWindow> CreateWindowAsync(object viewModel, bool isDialog, object ownerViewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        var session = this.CreateSession(viewModel, isDialog, ownerViewModel);
        if (this.Find(session.Window) != null)
            throw new InvalidOperationException("이미 열린 창입니다.");

        try
        {
            session.Attach(this.sessions);
            await ScreenExtensions.TryActivateAsync(viewModel);
            return session.Window;
        }
        catch
        {
            await session.AbortAsync();
            throw;
        }
    }

    /// <summary>화면 활성화 후 일반 창을 표시합니다.</summary>
    public Task ShowWindowAsync(object viewModel, object ownerViewModel = null) =>
        this.ShowAsync(viewModel, false, ownerViewModel);

    /// <summary>화면 활성화 후 모달 창을 표시하고 정리가 끝난 뒤 결과를 반환합니다.</summary>
    public Task<bool?> ShowDialogAsync(object viewModel, object ownerViewModel = null) =>
        this.ShowAsync(viewModel, true, ownerViewModel);

    private async Task<bool?> ShowAsync(object viewModel, bool isDialog, object ownerViewModel)
    {
        TWindow window = await this.CreateWindowAsync(viewModel, isDialog, ownerViewModel);
        var session = this.Find(window);
        try
        {
            if (isDialog) return await this.ShowModalAsync(window, session?.Owner);
            this.ShowWindow(window, session?.Owner);
            return null;
        }
        catch
        {
            if (session != null) await session.AbortAsync();
            throw;
        }
    }

    private WindowSession Find(TWindow window) =>
        this.sessions.Find(session => ReferenceEquals(session.Window, window));

    /// <summary>열린 창 모두가 허용하면 마지막에 연 창부터 닫습니다. 거절 후에는 재시도할 수 있습니다.</summary>
    public Task<bool> CloseAllAsync() => BeginClose(ref this.closingAll, this.CloseAllCoreAsync);

    // 사용자 코드가 동기적으로 닫기를 다시 요청해도 먼저 등록한 Task를 돌려줍니다.
    private static Task<bool> BeginClose(ref Task<bool> pending, Func<Task<bool>> close)
    {
        if (pending is { IsCompleted: false }) return pending;
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending = completion.Task;
        _ = CompleteAsync();
        return completion.Task;

        async Task CompleteAsync()
        {
            try { completion.SetResult(await close()); }
            catch (OperationCanceledException error) { completion.SetCanceled(error.CancellationToken); }
            catch (Exception error) { completion.SetException(error); }
        }
    }

    private async Task<bool> CloseAllCoreAsync()
    {
        var snapshot = this.sessions.AsEnumerable().Reverse().ToArray();
        foreach (var session in snapshot) session.Batch = this.closingAll;
        foreach (var session in snapshot)
            if (!await session.CheckForShutdownAsync()) return false;

        // 확인 대화상자가 열린 동안 새로 생긴 창에는 종료 동의를 받지 않았습니다.
        if (this.sessions.Except(snapshot).Any()) return false;
        foreach (var session in snapshot)
            if (!await session.CloseAsync(null, checkGuard: false)) return false;
        return this.sessions.Count == 0;
    }

    /// <summary>플랫폼 이벤트와 ViewModel의 닫기 요청을 한 경로에서 처리합니다.</summary>
    protected abstract class WindowSession : IChildDelegate
    {
        private static readonly ILogger logger = LogManager.GetLogger(typeof(WindowSession));
        private readonly object model;
        private readonly IDispatcher dispatcher;
        private List<WindowSession> sessions;
        private Task<bool> closing;
        private bool allowClose;
        private bool closed;
        private bool lifecycleClosed;
        internal Task<bool> Batch { get; set; }
        internal TWindow Owner { get; }

        /// <summary>이 연결이 관리하는 네이티브 창입니다.</summary>
        protected internal TWindow Window { get; }

        /// <summary>창, 화면과 창을 소유한 UI 스레드를 연결합니다.</summary>
        protected WindowSession(TWindow window, object model, IDispatcher dispatcher, TWindow owner = null)
        {
            this.Window = window;
            this.Owner = owner;
            this.model = model;
            this.dispatcher = dispatcher;
        }

        /// <summary>네이티브 창 이벤트를 연결합니다.</summary>
        protected abstract void Subscribe();
        /// <summary>네이티브 창 이벤트를 해제합니다.</summary>
        protected abstract void Unsubscribe();
        /// <summary>실제 창을 닫고 필요하면 대화상자 결과를 전달합니다.</summary>
        protected abstract void CloseWindow(bool? result);

        internal void Attach(List<WindowSession> sessions)
        {
            this.sessions = sessions;
            sessions.Add(this);
            if (this.model is IChild child) child.Parent = this;
            this.Subscribe();
        }

        private void Detach()
        {
            this.closed = true;
            this.Unsubscribe();
            this.sessions.Remove(this);
            if (this.model is IChild child && ReferenceEquals(child.Parent, this)) child.Parent = null;
        }

        /// <summary>최소화 시 비활성화하고, 복원 시 다시 활성화합니다.</summary>
        protected async void OnMinimizedChanged(bool minimized)
        {
            if (this.closed || this.lifecycleClosed) return;
            try
            {
                if (minimized) await ScreenExtensions.TryDeactivateAsync(this.model);
                else await ScreenExtensions.TryActivateAsync(this.model);
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { logger.Error(error); }
        }

        /// <summary>원래 닫기 이벤트를 보류하고 비동기 종료를 요청합니다.</summary>
        protected async void OnClosing(object sender, CancelEventArgs e)
        {
            if (this.allowClose || e.Cancel) return;
            e.Cancel = true;
            try { await this.CloseAsync(null); }
            catch (Exception error) { logger.Error(error); }
        }

        /// <summary>강제 종료를 포함해 이벤트 연결과 화면을 정리합니다.</summary>
        protected async void OnClosed(object sender, EventArgs e)
        {
            this.Detach();
            if (this.lifecycleClosed) return;
            try { await ScreenExtensions.TryCloseAsync(this.model); }
            catch (Exception error) { logger.Error(error); }
        }

        internal Task<bool> CheckForShutdownAsync() =>
            this.closing is { IsCompleted: false } ? this.closing : this.CanCloseAsync();

        private Task<bool> CanCloseAsync() =>
            !this.closed && this.model is IGuardClose guard ? guard.CanCloseAsync() : Task.FromResult(true);

        /// <inheritdoc/>
        public Task<bool> CloseItemAsync(object item, bool? dialogResult = null) =>
            ReferenceEquals(item, this.model) ? this.CloseAsync(dialogResult) : Task.FromResult(false);

        internal Task<bool> CloseAsync(bool? result, bool checkGuard = true)
        {
            if (this.closed) return Task.FromResult(true);
            if (checkGuard && this.Batch is { IsCompleted: false }) return this.Batch;
            return BeginClose(ref this.closing, () => this.CloseCoreAsync(result, checkGuard));
        }

        private async Task<bool> CloseCoreAsync(bool? result, bool checkGuard)
        {
            if (checkGuard && !await this.CanCloseAsync()) return false;
            await ScreenExtensions.TryCloseAsync(this.model);
            this.lifecycleClosed = true;
            // Closing 콜백이 동기적으로 끝나도 그 안에서 다시 Close하지 않습니다.
            await this.dispatcher.InvokeAsync(() =>
            {
                if (this.closed) return;
                this.allowClose = true;
                try { this.CloseWindow(result); }
                finally { this.allowClose = false; }
            }, DispatchPriority.Highest);
            return this.closed;
        }

        internal async Task AbortAsync()
        {
            if (this.closed) return;
            try
            {
                if (this.closing is { IsCompleted: false } && await this.closing) return;
                await ScreenExtensions.TryCloseAsync(this.model);
            }
            finally
            {
                // 활성화를 취소한 종료 작업이 실패해도 표시되지 않은 창을 남기지 않습니다.
                if (!this.closed)
                {
                    this.Detach();
                    this.CloseWindow(null);
                }
            }
        }
    }
}
