using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Gyedo.Samples.CustomStartup;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Gyedo.Samples.Gallery;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override async void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        if (Design.IsDesignMode || this.ApplicationLifetime == null) return;

        var args = (this.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Args ?? [];
        if (args.Contains("--custom-startup"))
        {
            var builder = Host.CreateApplicationBuilder();
            builder.ConfigureGyedo(this, views => views.ViewModelNameSuffix = "VM");
            builder.Services.AddSingleton<MainVM>();
            var host = builder.Build();
            await this.StartGyedoAsync(host, () => host.Services.GetRequiredService<IWindowService>()
                .ShowWindowAsync(host.Services.GetRequiredService<MainVM>()));
            return;
        }

        await new GalleryBootstrapper().StartAsync(this);
    }
}
