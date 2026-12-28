using Gyedo.Logging;
using Gyedo.Xaml;
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;

namespace Gyedo;

/// <summary>
/// Responsible for managing views. Locates the correct view, instantiates it, attaches it to its ViewModel correctly, and handles the View.Model attached property
/// </summary>
public interface IViewManager
{
    /// <summary>
    /// IScreenState 또는 IViewAware 모델의 연결된 WPF View를 반환합니다.
    /// 일반 모델은 여러 View에 표시할 수 있으므로 캐시하지 않고 null을 반환합니다.
    /// </summary>
    UIElement GetView(object model);

    /// <summary>
    /// Called by View whenever its current View.Model changes. Will locate and instantiate the correct view, and set it as the target's Content
    /// </summary>
    /// <param name="targetLocation">Thing which View.Model was changed on. Will have its Content set</param>
    /// <param name="oldValue">Previous value of View.Model</param>
    /// <param name="newValue">New value of View.Model</param>
    void OnModelChanged(DependencyObject targetLocation, object oldValue, object newValue);

    /// <summary>
    /// Given a ViewModel instance, locate its View type (using LocateViewForModel), and instantiates it
    /// </summary>
    /// <param name="model">ViewModel to locate and instantiate the View for</param>
    /// <returns>Instantiated and setup view</returns>
    UIElement CreateViewForModel(object model);

    /// <summary>
    /// Given an instance of a ViewModel and an instance of its View, bind the two together
    /// </summary>
    /// <param name="view">View to bind to the ViewModel</param>
    /// <param name="viewModel">ViewModel to bind the View to</param>
    void BindViewToModel(UIElement view, object viewModel);

    /// <summary>
    /// Create a View for the given ViewModel, and bind the two together, if the model doesn't already have a view
    /// </summary>
    /// <param name="model">ViewModel to create a Veiw for</param>
    /// <returns>Newly created View, bound to the given ViewModel</returns>
    UIElement CreateAndBindViewForModelIfNecessary(object model);
}

/// <summary>
/// Default implementation of ViewManager. Responsible for locating, creating, and setting up Views for View.Model.
/// </summary>
public class ViewManager : ViewLocator, IViewManager
{
    private static readonly ILogger logger = LogManager.GetLogger(typeof(ViewManager));
    private readonly ConditionalWeakTable<object, ViewBinding> views = new();

    /// <summary>공통 탐색 규칙과 WPF View 생성을 연결합니다.</summary>
    public ViewManager(ViewManagerConfig config) : base(config) { }

    /// <summary>
    /// Called by View whenever its current View.Model changes. Will locate and instantiate the correct view, and set it as the target's Content
    /// </summary>
    /// <param name="targetLocation">Thing which View.Model was changed on. Will have its Content set</param>
    /// <param name="oldValue">Previous value of View.Model</param>
    /// <param name="newValue">New value of View.Model</param>
    public virtual void OnModelChanged(DependencyObject targetLocation, object oldValue, object newValue)
    {
        if (oldValue == newValue)
            return;

        if (newValue != null)
        {
            logger.Info("View.Model changed for {0} from {1} to {2}", targetLocation, oldValue, newValue);
            UIElement view = this.CreateAndBindViewForModelIfNecessary(newValue);
            if (view is Window)
            {
                var e = new GyedoInvalidViewTypeException(string.Format("g:View.Model=\"...\" tried to show a View of type '{0}', but that View derives from the Window class. " +
                "Make sure any Views you display using g:View.Model=\"...\" do not derive from Window (use UserControl or similar)", view.GetType().Name));
                logger.Error(e);
                throw e;
            }
            View.SetContentProperty(targetLocation, view);
        }
        else
        {
            logger.Info("View.Model cleared for {0}, from {1}", targetLocation, oldValue);
            View.SetContentProperty(targetLocation, null);
        }
    }

    /// <summary>
    /// Create a View for the given ViewModel, and bind the two together, if the model doesn't already have a view
    /// </summary>
    /// <param name="model">ViewModel to create a Veiw for</param>
    /// <returns>Newly created View, bound to the given ViewModel</returns>
    public virtual UIElement CreateAndBindViewForModelIfNecessary(object model)
    {
        UIElement view = this.GetView(model);
        if (view != null)
        {
            logger.Info("ViewModel {0} already has a View attached to it. Not attaching another", model);
            return view;
        }

        return this.CreateAndBindViewForModel(model);
    }

    /// <inheritdoc/>
    public virtual UIElement GetView(object model)
    {
        if (model == null)
            return null;

        return this.views.TryGetValue(model, out ViewBinding binding)
            ? binding.View
            : (model as IViewAware)?.View;
    }

    /// <summary>
    /// Create a View for the given ViewModel, and bind the two together
    /// </summary>
    /// <param name="model">ViewModel to create a Veiw for</param>
    /// <returns>Newly created View, bound to the given ViewModel</returns>
    protected virtual UIElement CreateAndBindViewForModel(object model)
    {
        logger.Info("Instantiating and binding a new View to ViewModel {0}", model);
        UIElement view = this.CreateViewForModel(model);
        this.BindViewToModel(view, model);
        return view;
    }

    /// <summary>
    /// Given a ViewModel instance, locate its View type (using LocateViewForModel), and instantiates it
    /// </summary>
    /// <param name="model">ViewModel to locate and instantiate the View for</param>
    /// <returns>Instantiated and setup view</returns>
    public virtual UIElement CreateViewForModel(object model)
    {
        Type viewType = this.LocateViewForModel(model.GetType());

        if (viewType.IsAbstract || !typeof(UIElement).IsAssignableFrom(viewType))
        {
            var e = new GyedoViewLocationException(string.Format("Found type for view: {0}, but it wasn't a class derived from UIElement", viewType.Name), viewType.Name);
            logger.Error(e);
            throw e;
        }

        var view = (UIElement)this.ViewFactory(viewType);

        this.InitializeView(view, viewType);

        return view;
    }

    /// <summary>
    /// Given a view, take steps to initialize it (for example calling InitializeComponent)
    /// </summary>
    /// <param name="view">View to initialize</param>
    /// <param name="viewType">Type of view, passed for efficiency reasons</param>
    public virtual void InitializeView(UIElement view, Type viewType)
    {
        // If it doesn't have a code-behind, this won't be called
        // We have to use this reflection here, since the InitializeComponent is a method on the View, not on any of its base classes
        MethodInfo initializer = viewType.GetMethod("InitializeComponent", BindingFlags.Public | BindingFlags.Instance);
        if (initializer != null)
            initializer.Invoke(view, null);
    }

    /// <summary>
    /// Given an instance of a ViewModel and an instance of its View, bind the two together
    /// </summary>
    /// <param name="view">View to bind to the ViewModel</param>
    /// <param name="viewModel">ViewModel to bind the View to</param>
    public virtual void BindViewToModel(UIElement view, object viewModel)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(viewModel);

        UIElement existingView = this.GetView(viewModel);
        if (existingView != null && !ReferenceEquals(existingView, view))
            throw new InvalidOperationException("ViewModel에 이미 다른 View가 연결되어 있습니다.");

        if (this.views.TryGetValue(viewModel, out _))
            return;

        if (view is FrameworkElement viewAsFrameworkElement)
        {
            logger.Info("Setting {0}'s DataContext to {1}", view, viewModel);
            viewAsFrameworkElement.DataContext = viewModel;
        }

        if (viewModel is IViewAware viewModelAsViewAware && existingView == null)
        {
            logger.Info("Setting {0}'s View to {1}", viewModel, view);
            viewModelAsViewAware.AttachView(view);
        }

        bool cacheView = viewModel is IScreenState or IViewAware;
        if (!cacheView && viewModel is not IViewLifecycleAware)
            return;

        // 일반 모델의 로딩 알림은 각 View가 보유합니다. 모델별 View 캐시는 만들지 않습니다.
        var binding = new ViewBinding(this, viewModel, view);
        if (cacheView)
            this.views.Add(viewModel, binding);
        try
        {
            binding.Attach();
        }
        catch
        {
            binding.Release();
            throw;
        }
    }

    // View와 이벤트 연결은 UI 어댑터가 관리합니다. 코어에는 WPF 객체를 전달하지 않습니다.
    private sealed class ViewBinding
    {
        private readonly ViewManager owner;
        private readonly WeakReference<object> model;
        private int released;

        public UIElement View { get; }

        public ViewBinding(ViewManager owner, object model, UIElement view)
        {
            this.owner = owner;
            this.model = new WeakReference<object>(model);
            this.View = view;
        }

        public void Attach()
        {
            if (!this.model.TryGetTarget(out object target))
                return;

            if (target is IViewLifecycleAware lifecycle)
                lifecycle.ViewReleaseRequested += this.OnViewReleaseRequested;
            else if (target is IScreenState screen)
                screen.Closed += this.OnScreenClosed;
            if (this.View is Window window)
                window.Closed += this.OnWindowClosed;
            if (target is IViewLifecycleAware && this.View is FrameworkElement element)
            {
                element.Loaded += this.OnLoaded;
                if (element.IsLoaded)
                    this.OnLoaded(element, new RoutedEventArgs(FrameworkElement.LoadedEvent));
            }
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (Volatile.Read(ref this.released) == 0 && this.model.TryGetTarget(out object target) && target is IViewLifecycleAware lifecycle)
            {
                try { await lifecycle.ViewLoadedAsync(); }
                catch (Exception exception) { logger.Error(exception, "View loading failed"); }
            }
        }

        private void OnViewReleaseRequested(object sender, EventArgs e) => this.Release();

        private void OnScreenClosed(object sender, CloseEventArgs e) => this.Release();

        private void OnWindowClosed(object sender, EventArgs e) => this.Release();

        public void Release()
        {
            if (Interlocked.Exchange(ref this.released, 1) != 0)
                return;

            if (this.model.TryGetTarget(out object target))
            {
                if (target is IViewLifecycleAware lifecycle)
                    lifecycle.ViewReleaseRequested -= this.OnViewReleaseRequested;
                else if (target is IScreenState screen)
                    screen.Closed -= this.OnScreenClosed;
                if (this.owner.views.TryGetValue(target, out ViewBinding current) && ReferenceEquals(current, this))
                    this.owner.views.Remove(target);
            }

            // 코어의 종료를 UI 스레드 대기로 막지 않습니다. 지연된 Loaded는 released로 차단합니다.
            if (this.View.Dispatcher.CheckAccess())
                this.DetachViewEvents();
            else
                this.View.Dispatcher.BeginInvoke(new Action(this.DetachViewEvents));
        }

        private void DetachViewEvents()
        {
            if (this.View is FrameworkElement element)
                element.Loaded -= this.OnLoaded;
            if (this.View is Window window)
                window.Closed -= this.OnWindowClosed;
        }
    }
}
