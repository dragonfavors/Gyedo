namespace Gyedo.Samples.OverridingViewManager;

public class CustomViewManager(ViewManagerConfig config) : ViewManager(config)
{
    protected override Type LocateViewForModel(Type modelType) =>
        modelType == typeof(ShellViewModel) ? typeof(CustomView) :
        modelType == typeof(CustomStartup.MainVM) ? typeof(CustomStartup.MainView) :
        base.LocateViewForModel(modelType);
}
