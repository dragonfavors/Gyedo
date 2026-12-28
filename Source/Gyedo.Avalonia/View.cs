using Avalonia;
using Avalonia.Controls;
using Avalonia.Metadata;

[assembly: XmlnsDefinition("https://github.com/dragonfavors/Gyedo", "Gyedo.Avalonia")]
[assembly: XmlnsPrefix("https://github.com/dragonfavors/Gyedo", "g")]

namespace Gyedo.Avalonia;

/// <summary>g:View.Model은 상위 View에서 전달받은 ViewManager로 콘텐츠를 만듭니다.</summary>
public static class View
{
    public static readonly AttachedProperty<object> ModelProperty =
        AvaloniaProperty.RegisterAttached<ContentControl, object>("Model", typeof(View));
    public static readonly AttachedProperty<IViewManager> ManagerProperty =
        AvaloniaProperty.RegisterAttached<Control, IViewManager>("Manager", typeof(View), inherits: true);

    static View()
    {
        ModelProperty.Changed.AddClassHandler<ContentControl>((control, _) => Update(control));
        ManagerProperty.Changed.AddClassHandler<ContentControl>((control, _) =>
        {
            if (GetModel(control) != null) Update(control);
        });
    }

    public static object GetModel(ContentControl target) => target.GetValue(ModelProperty);
    public static void SetModel(ContentControl target, object value) => target.SetValue(ModelProperty, value);
    public static IViewManager GetManager(Control target) => target.GetValue(ManagerProperty);
    public static void SetManager(Control target, IViewManager value) => target.SetValue(ManagerProperty, value);

    private static void Update(ContentControl target)
    {
        object model = GetModel(target);
        if (Design.IsDesignMode)
        {
            target.Content = model?.GetType().Name;
            return;
        }

        Control view = model == null ? null : GetManager(target)?.CreateAndBindViewForModelIfNecessary(model);
        if (view is Window)
            throw new GyedoInvalidViewTypeException("g:View.Model에는 Window 대신 UserControl을 사용하세요.");
        target.Content = view;
    }
}
