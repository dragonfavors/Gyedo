using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Threading;

namespace Gyedo.Avalonia;

internal sealed class InAppHost : Grid
{
    private TopLevel topLevel;
    private readonly Window owner;
    private readonly InAppWindowManager manager;
    private bool presenterEnabled;
    private IInputElement previousFocus;

    public InAppHost(InAppWindowManager manager, Window owner = null)
    {
        this.manager = manager;
        this.owner = owner;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        this.topLevel = TopLevel.GetTopLevel(this);
        if (this.topLevel != null)
        {
            this.topLevel.BackRequested += this.BackRequested;
            this.topLevel.KeyDown += this.KeyPressed;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        this.Unhook();
        base.OnDetachedFromVisualTree(e);
    }

    private void Unhook()
    {
        if (this.topLevel != null)
        {
            this.topLevel.BackRequested -= this.BackRequested;
            this.topLevel.KeyDown -= this.KeyPressed;
        }
        this.topLevel = null;
    }

    public void Disconnect()
    {
        this.Unhook();
        foreach (var layer in this.Children.OfType<InAppLayer>()) layer.Dismiss.Click -= this.BackRequested;
        this.Children.Clear();
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) this.BackRequested(this, e);
    }

    private async void BackRequested(object sender, RoutedEventArgs e)
    {
        if (e.Handled || !this.manager.CanGoBack) return;
        e.Handled = true;
        try { await this.manager.GoBackAsync(); }
        catch (Exception error) { Logging.LogManager.GetLogger(typeof(InAppHost)).Error(error); }
    }

    public void Push(InAppWindowManager.Page page)
    {
        var previous = this.Children.LastOrDefault();
        if (previous != null)
        {
            previous.IsEnabled = false;
            if (!page.Dialog) previous.IsVisible = false;
        }
        else if (this.owner?.Presenter is { } presenter)
        {
            this.presenterEnabled = presenter.IsEnabled;
            this.previousFocus = this.owner.FocusManager?.GetFocusedElement();
            presenter.SetCurrentValue(IsEnabledProperty, false);
        }

        if (previous == null && this.owner == null && !page.Dialog)
        {
            page.Layer = new Grid { Children = { page.View } };
        }
        else
        {
            var layer = new InAppLayer(page.View, page.Dialog, (page.Model as IHaveDisplayName)?.DisplayName);
            layer.Dismiss.Click += this.BackRequested;
            page.Layer = layer;
        }
        this.Children.Add(page.Layer);
        if (page.Layer is InAppLayer visible)
            Dispatcher.UIThread.Post(() => visible.Dismiss.Focus(), DispatcherPriority.Loaded);
    }

    public void Remove(InAppWindowManager.Page page)
    {
        bool wasTop = this.Children.LastOrDefault() == page.Layer;
        if (page.Layer is InAppLayer layer) layer.Dismiss.Click -= this.BackRequested;
        this.Children.Remove(page.Layer);
        if (wasTop && this.Children.LastOrDefault() is { } previous)
        {
            previous.IsVisible = true;
            previous.IsEnabled = true;
            if (previous is InAppLayer active) active.Dismiss.Focus();
        }
        else if (this.Children.Count == 0 && this.owner?.Presenter is { } presenter)
        {
            presenter.SetCurrentValue(IsEnabledProperty, this.presenterEnabled);
            this.previousFocus?.Focus();
            this.previousFocus = null;
        }
    }
}
