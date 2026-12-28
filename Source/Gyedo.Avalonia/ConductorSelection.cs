using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Gyedo.Logging;

namespace Gyedo.Avalonia;

/// <summary>탭 선택과 비동기 탐색을 연결하고, 거절·실패 시 기존 선택으로 되돌립니다.</summary>
public static class ConductorSelection
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<SelectingItemsControl, bool>("IsEnabled", typeof(ConductorSelection));
    private static readonly AttachedProperty<bool> ChangingProperty =
        AvaloniaProperty.RegisterAttached<SelectingItemsControl, bool>("Changing", typeof(ConductorSelection));

    static ConductorSelection()
    {
        IsEnabledProperty.Changed.AddClassHandler<SelectingItemsControl>((selector, _) =>
        {
            if (GetIsEnabled(selector)) selector.SelectionChanged += OnSelectionChanged;
            else selector.SelectionChanged -= OnSelectionChanged;
        });
    }

    public static bool GetIsEnabled(SelectingItemsControl selector) => selector.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(SelectingItemsControl selector, bool enabled) => selector.SetValue(IsEnabledProperty, enabled);

    private static async void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selector = (SelectingItemsControl)sender;
        if (e.Source != selector || !selector.IsLoaded || selector.GetValue(ChangingProperty) ||
            selector.DataContext is not IActiveItemConductor conductor ||
            selector.SelectedItem == null || ReferenceEquals(selector.SelectedItem, conductor.ActiveItem)) return;

        selector.SetValue(ChangingProperty, true);
        bool enabled = selector.IsEnabled;
        selector.SetCurrentValue(Control.IsEnabledProperty, false);
        try { await conductor.ActivateItemAsync(selector.SelectedItem); }
        catch (OperationCanceledException) { }
        catch (Exception error) { LogManager.GetLogger(typeof(ConductorSelection)).Error(error); }
        finally
        {
            if (ReferenceEquals(selector.DataContext, conductor))
                selector.SetCurrentValue(SelectingItemsControl.SelectedItemProperty, conductor.ActiveItem);
            selector.SetCurrentValue(Control.IsEnabledProperty, enabled);
            selector.ClearValue(ChangingProperty);
        }
    }
}
