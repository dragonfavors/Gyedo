using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Company.GyedoAvalonia1;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override async void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        if (Design.IsDesignMode) return;
        await new Bootstrapper().StartAsync(this);
    }
}
