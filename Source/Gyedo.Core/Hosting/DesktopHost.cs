using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace Gyedo.Hosting;

/// <summary>UI 앱 한 개의 호스트 시작, 종료 확인, 서비스 정리와 폐기를 관리합니다.</summary>
public abstract class DesktopHost<TWindowManager> : IDisposable, IAsyncDisposable where TWindowManager : class, IWindowLifetime
{
    private readonly object gate = new();
    private readonly AsyncLocal<bool> launching = new();
    private TaskCompletionSource start;
    private TaskCompletionSource stop;
    private TaskCompletionSource shutdown;
    private CancellationTokenRegistration stoppingRegistration;
    private int stopping;
    private int disposed;

    /// <summary>앱이 제공하거나 부트스트래퍼가 생성한 호스트입니다.</summary>
    public IHost Host { get; private set; }

    /// <summary>시작한 호스트의 서비스 공급자입니다.</summary>
    public IServiceProvider Services => this.Host?.Services
        ?? throw new InvalidOperationException("호스트가 아직 시작되지 않았습니다.");

    /// <summary>호스트 구성 전에 플랫폼 이벤트와 리소스를 연결합니다.</summary>
    protected virtual void Attach() { }

    /// <summary>호스트 구성 직후 서비스 시작을 기다리기 전에 UI 진입점을 연결합니다.</summary>
    protected virtual void OnHostBuilt() { }

    /// <summary>종료 처리를 UI 스레드에 예약합니다.</summary>
    protected abstract void Post(Action action);

    /// <summary>플랫폼의 메시지 루프를 종료합니다.</summary>
    protected abstract Task ExitAsync(int exitCode);

    /// <summary>호스트 정리가 끝나면 네이티브 이벤트와 리소스를 해제합니다.</summary>
    protected virtual void Detach() { }

    /// <summary>호스트를 한 번만 시작합니다. 종료 요청이 이미 들어왔다면 첫 창을 열지 않습니다.</summary>
    public Task StartAsync(Func<IHost> build, Func<Task> launch, CancellationToken cancellationToken = default)
    {
        lock (this.gate)
        {
            ObjectDisposedException.ThrowIf(this.disposed != 0, this);
            if (this.start != null) return this.start.Task;
            this.start = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        return Track(this.start, this.StartCoreAsync(build, launch, cancellationToken));
    }

    // 콜백이 동기적으로 재진입해도 같은 Task를 받도록 먼저 등록한 뒤 잠금 밖에서 실행합니다.
    private static Task Track(TaskCompletionSource completion, Task operation)
    {
        _ = CompleteAsync();
        return completion.Task;

        async Task CompleteAsync()
        {
            await operation.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            completion.SetFromTask(operation);
        }
    }

    private async Task StartCoreAsync(Func<IHost> build, Func<Task> launch, CancellationToken cancellationToken)
    {
        IHostApplicationLifetime lifetime = null;
        try
        {
            this.Attach();
            this.Host = build();
            this.OnHostBuilt();
            lifetime = this.Services.GetRequiredService<IHostApplicationLifetime>();
            this.stoppingRegistration = lifetime.ApplicationStopping.Register(this.OnHostStopping);
            await this.Host.StartAsync(cancellationToken);
            if (Volatile.Read(ref this.stopping) != 0 || lifetime.ApplicationStopping.IsCancellationRequested) return;

            this.launching.Value = true;
            try { await launch(); }
            finally { this.launching.Value = false; }
        }
        catch (OperationCanceledException) when (lifetime?.ApplicationStopping.IsCancellationRequested == true
            && !cancellationToken.IsCancellationRequested)
        {
            // StopApplication이 시작을 취소한 경우 OnHostStopping에서 예약한 정상 종료를 따릅니다.
        }
        catch
        {
            await this.StopAndDisposeAsync(CancellationToken.None);
            throw;
        }
    }

    private void OnHostStopping()
    {
        if (Volatile.Read(ref this.stopping) == 0) this.Post(this.RequestShutdown);
    }

    /// <summary>네이티브 이벤트에서 전달한 종료 요청의 오류를 기록합니다.</summary>
    protected async void RequestShutdown()
    {
        if (Volatile.Read(ref this.disposed) != 0) return;
        try { await this.ShutdownAsync(); }
        catch (Exception error) { Trace.TraceError("호스트 종료 실패: {0}", error); }
    }

    /// <summary>창이 모두 닫힌 뒤 호스트와 UI를 종료합니다. 거절된 종료 요청은 다시 시도할 수 있습니다.</summary>
    public Task ShutdownAsync(int exitCode = 0)
    {
        TaskCompletionSource pending;
        lock (this.gate)
        {
            if (this.shutdown != null && (!this.shutdown.Task.IsCompleted || this.disposed != 0))
                return this.shutdown.Task;
            pending = this.shutdown = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        return Track(pending, this.ShutdownCoreAsync(exitCode));
    }

    private async Task ShutdownCoreAsync(int exitCode)
    {
        if (Volatile.Read(ref this.disposed) == 0 && this.Host != null &&
            this.Services.GetService<TWindowManager>() is { } windows && !await windows.CloseAllAsync()) return;

        try { await this.StopAsync(); }
        catch
        {
            if (exitCode == 0) exitCode = 1;
            throw;
        }
        finally { await this.ExitAsync(exitCode); }
    }

    /// <summary>시작 중인 서비스가 끝날 때까지 기다린 뒤 호스트만 정리합니다.</summary>
    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        lock (this.gate)
        {
            if (this.stop != null) return this.stop.Task;
            this.stop = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        return Track(this.stop, this.StopCoreAsync(cancellationToken));
    }

    private async Task StopCoreAsync(CancellationToken cancellationToken)
    {
        Interlocked.Exchange(ref this.stopping, 1);
        // 첫 화면을 열지 않고 LaunchAsync 안에서 종료하는 경우 자기 자신을 기다리지 않습니다.
        if (this.start != null && !this.launching.Value)
        {
            try { await this.start.Task; }
            catch { return; } // 시작 실패 경로에서 이미 정리했습니다.
        }
        await this.StopAndDisposeAsync(cancellationToken);
    }

    private bool BeginDispose()
    {
        Interlocked.Exchange(ref this.stopping, 1);
        if (Interlocked.Exchange(ref this.disposed, 1) != 0) return false;
        this.stoppingRegistration.Dispose();
        return true;
    }

    private async Task StopAndDisposeAsync(CancellationToken cancellationToken)
    {
        if (!this.BeginDispose()) return;
        try
        {
            if (this.Host != null) await this.Host.StopAsync(cancellationToken);
        }
        finally
        {
            try
            {
                if (this.Host is IAsyncDisposable asyncHost) await asyncHost.DisposeAsync();
                else this.Host?.Dispose();
            }
            finally { this.Detach(); }
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await this.StopAsync();

    /// <summary>메시지 루프가 강제로 종료된 경우 동기 방식으로 해제합니다.</summary>
    public void Dispose()
    {
        if (!this.BeginDispose()) return;
        try { this.Host?.Dispose(); }
        finally { this.Detach(); }
    }
}
