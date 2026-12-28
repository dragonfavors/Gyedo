using Avalonia.Threading;

namespace Gyedo.Avalonia;

/// <summary>Gyedo의 실행 우선순위와 취소를 Avalonia UI 대기열에 연결합니다.</summary>
public sealed class ApplicationDispatcher(Dispatcher dispatcher) : IDispatcher
{
    private readonly Dispatcher dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    public ApplicationDispatcher() : this(Dispatcher.UIThread) { }
    public bool IsCurrent => this.dispatcher.CheckAccess();

    private static DispatcherPriority Map(DispatchPriority priority) => priority switch
    {
        DispatchPriority.Lowest => DispatcherPriority.Background,
        DispatchPriority.Low => DispatcherPriority.Input,
        DispatchPriority.Middle => DispatcherPriority.Loaded,
        DispatchPriority.High => DispatcherPriority.Render,
        DispatchPriority.Highest => DispatcherPriority.Normal,
        _ => throw new ArgumentOutOfRangeException(nameof(priority))
    };

    public void Post(Action action, DispatchPriority priority = DispatchPriority.Lowest)
    {
        ArgumentNullException.ThrowIfNull(action);
        this.dispatcher.Post(action, Map(priority));
    }

    public void Send(Action action, DispatchPriority priority = DispatchPriority.Lowest)
    {
        ArgumentNullException.ThrowIfNull(action);
        DispatcherPriority native = Map(priority);
        if (this.IsCurrent) action();
        else this.dispatcher.Invoke(action, native);
    }

    public Task InvokeAsync(Action action, DispatchPriority priority = DispatchPriority.Lowest, CancellationToken cancellationToken = default) =>
        this.dispatcher.InvokeAsync(action, Map(priority), cancellationToken).GetTask();

    public Task<T> InvokeAsync<T>(Func<T> action, DispatchPriority priority = DispatchPriority.Lowest, CancellationToken cancellationToken = default) =>
        this.dispatcher.InvokeAsync(action, Map(priority), cancellationToken).GetTask();

    public Task InvokeAsync(Func<Task> action, DispatchPriority priority = DispatchPriority.Lowest, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        return this.InvokeAsync<Task>(() => action() ?? throw new InvalidOperationException("콜백은 Task를 반환해야 합니다."),
            priority, cancellationToken).Unwrap();
    }

    public Task<T> InvokeAsync<T>(Func<Task<T>> action, DispatchPriority priority = DispatchPriority.Lowest, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        return this.InvokeAsync<Task<T>>(() => action() ?? throw new InvalidOperationException("콜백은 Task를 반환해야 합니다."),
            priority, cancellationToken).Unwrap();
    }
}
