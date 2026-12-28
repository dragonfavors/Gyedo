using Microsoft.Extensions.DependencyInjection;

namespace Gyedo.Samples.Playground;

public class Bootstrapper : Bootstrapper<ShellViewModel>
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ILesson, JourneyViewModel>();
        services.AddSingleton<ILesson, MessagingViewModel>();
        services.AddSingleton<ILesson, DialogsViewModel>();
        services.AddSingleton<ILesson, FormViewModel>();
        services.AddSingleton<ILesson, DispatchViewModel>();
        services.AddTransient<IModelValidator<FormViewModel>, TripValidator>();
    }
}
