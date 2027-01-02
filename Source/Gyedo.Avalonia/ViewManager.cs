using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gyedo.Logging;

namespace Gyedo.Avalonia;

public interface IViewManager
{
    Control GetView(object model);
    Control CreateViewForModel(object model);
    void BindViewToModel(Control view, object model);
    Control CreateAndBindViewForModelIfNecessary(object model);

    /// <summary>Activity가 교체될 때 화면의 상태를 유지하고 이전 UI 연결을 해제합니다.</summary>
    void ReleaseViews() { }
}

/// <summary>공통 규칙으로 Avalonia View를 찾고 Screen이 닫힐 때까지 재사용합니다.</summary>
public class ViewManager(ViewManagerConfig config) : ViewLocator(config), IViewManager
{
    private readonly ConditionalWeakTable<object, Connection> views = new();

    public virtual Control GetView(object model) =>
        model != null && this.views.TryGetValue(model, out var connection) ? connection.View : null;

    public virtual Control CreateViewForModel(object model)
    {
        ArgumentNullException.ThrowIfNull(model);
        Type type = this.LocateViewForModel(model.GetType());
        if (type.IsAbstract || !typeof(Control).IsAssignableFrom(type))
            throw new GyedoInvalidViewTypeException($"{type.FullName}은 생성할 수 있는 Avalonia Control이어야 합니다.");
        return this.ViewFactory(type) as Control ??
            throw new GyedoInvalidViewTypeException($"ViewFactory가 {type.FullName}을 만들지 못했습니다.");
    }

    public virtual Control CreateAndBindViewForModelIfNecessary(object model)
    {
        if (this.GetView(model) is Control existing) return existing;
        Control view = this.CreateViewForModel(model);
        this.BindViewToModel(view, model);
        return view;
    }

    public virtual void BindViewToModel(Control view, object model)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(model);
        if (this.GetView(model) is Control existing)
        {
            if (existing != view)
                throw new InvalidOperationException("이미 다른 View가 연결된 화면입니다.");
            return;
        }

        View.SetManager(view, this);
        view.DataContext = model;
        if (model is IScreenState or IViewLifecycleAware)
        {
            var connection = new Connection(this, view, model);
            if (model is IScreenState) this.views.Add(model, connection);
            connection.Attach();
        }
    }

    public virtual void ReleaseViews()
    {
        Dispatcher.UIThread.VerifyAccess();
        foreach (var item in this.views.ToArray()) item.Value.Release(this, EventArgs.Empty);
    }

    // View 연결은 즉시 해제하고 UI 이벤트 구독 해제만 UI 스레드로 넘깁니다.
    private sealed class Connection(ViewManager owner, Control view, object model)
    {
        public Control View => view;
        private int released;

        public void Attach()
        {
            if (view is Window window) window.Closed += this.Release;
            if (model is IViewLifecycleAware lifecycle)
            {
                lifecycle.ViewReleaseRequested += this.Release;
                view.Loaded += this.OnLoaded;
                if (view.IsLoaded) this.OnLoaded(view, null);
            }
            else if (model is IScreenState screen) screen.Closed += this.Release;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (Volatile.Read(ref this.released) != 0) return;
            try { await ((IViewLifecycleAware)model).ViewLoadedAsync(); }
            catch (Exception error) { LogManager.GetLogger(typeof(ViewManager)).Error(error); }
        }

        public void Release(object sender, EventArgs e)
        {
            if (Interlocked.Exchange(ref this.released, 1) != 0) return;
            if (model is IViewLifecycleAware lifecycle) lifecycle.ViewReleaseRequested -= this.Release;
            else if (model is IScreenState screen) screen.Closed -= this.Release;
            owner.views.Remove(model);
            if (Dispatcher.UIThread.CheckAccess()) this.Detach();
            else Dispatcher.UIThread.Post(this.Detach);
        }

        private void Detach()
        {
            view.Loaded -= this.OnLoaded;
            if (view is Window window) window.Closed -= this.Release;
        }
    }
}
