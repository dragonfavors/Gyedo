using Company.GyedoAvalonia1.Pages;
using Gyedo.Avalonia;
using Microsoft.Extensions.DependencyInjection;

namespace Company.GyedoAvalonia1;

public class Bootstrapper : Bootstrapper<ShellViewModel>
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        // 기본 서비스도 앱 내부에 표시하려면 다음 줄을 사용하세요.
        // services.UseInAppWindowService();
    }
}
