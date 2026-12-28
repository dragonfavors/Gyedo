using Company.GyedoAvalonia1.Pages;
using Gyedo.Avalonia;
using Microsoft.Extensions.DependencyInjection;

namespace Company.GyedoAvalonia1;

public class Bootstrapper : Bootstrapper<ShellViewModel>
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        // 앱에서 사용할 서비스를 등록합니다.
    }
}
