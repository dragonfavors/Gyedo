namespace Gyedo.Samples.OverridingViewManager;

public class CustomViewManager(ViewManagerConfig config) : ViewManager(config)
{
    protected override Type LocateViewForModel(Type modelType) =>
        modelType == typeof(ShellViewModel) ? typeof(CustomWindow) : base.LocateViewForModel(modelType);
}
