using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using System;
using System.Reflection;
using System.Threading.Tasks;

namespace Gyedo.Hosting;

/// <summary>UI 어댑터에서 사용하는 호스트 구성과 서비스 등록 규칙입니다.</summary>
public abstract class DesktopBootstrapper
{
    /// <summary>실행 파일 폴더를 설정 기준 경로로 사용합니다.</summary>
    protected virtual HostApplicationBuilder CreateHostBuilder(string[] args) =>
        Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args ?? Array.Empty<string>(),
            ContentRootPath = AppContext.BaseDirectory
        });

    /// <summary>설정, 로깅과 호스트 옵션을 구성합니다.</summary>
    protected virtual void ConfigureHost(HostApplicationBuilder builder) { }

    /// <summary>앱 서비스를 기본 구현보다 먼저 등록합니다.</summary>
    protected virtual void ConfigureServices(IServiceCollection services) { }

    /// <summary>UI 어댑터의 서비스와 루트 화면을 등록합니다.</summary>
    protected virtual void DefaultConfigureServices(IServiceCollection services) { }

    /// <summary>호스트 시작 후 첫 화면을 표시합니다.</summary>
    protected abstract Task LaunchAsync();

    /// <summary>호스트 구성과 DI 검증을 같은 순서로 실행합니다.</summary>
    protected IHost CreateHost(string[] args, IHostLifetime lifetime = null)
    {
        var builder = this.CreateHostBuilder(args);
        builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        }));
        if (lifetime != null) builder.Services.AddSingleton(lifetime);
        this.ConfigureHost(builder);
        this.ConfigureServices(builder.Services);
        this.DefaultConfigureServices(builder.Services);
        return builder.Build();
    }

    /// <summary>구체 루트 타입의 생성과 폐기를 호스트에 맡깁니다. 추상 타입은 앱에서 구현을 등록합니다.</summary>
    protected static void AddRoot<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TRoot>(IServiceCollection services) where TRoot : class
    {
        if (!typeof(TRoot).IsAbstract) services.TryAddSingleton<TRoot>();
    }

    /// <summary>기본 View 탐색 설정과 앱에서 지정한 생성 규칙을 결합합니다.</summary>
    public static ViewManagerConfig CreateViewConfig(IServiceProvider services, Assembly assembly,
        Action<ViewManagerConfig> configure = null)
    {
        var config = new ViewManagerConfig
        {
            ViewAssemblies = [assembly],
            ViewFactory = type => ActivatorUtilities.GetServiceOrCreateInstance(services, type)
        };
        configure?.Invoke(config);
        return config;
    }

    /// <summary>두 플랫폼이 공유하는 기본 서비스와 어댑터별 싱글턴을 등록합니다.</summary>
    public static void AddServices<
        TViewManager,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TViewImplementation,
        TWindowManager,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TWindowImplementation>(
        IServiceCollection services, Func<IServiceProvider, ViewManagerConfig> viewConfig)
        where TViewManager : class
        where TViewImplementation : class, TViewManager
        where TWindowManager : class, IWindowLifetime
        where TWindowImplementation : class, TWindowManager
    {
        services.TryAddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        services.TryAddSingleton(viewConfig);
        services.TryAddSingleton<TViewImplementation>();
        services.TryAddSingleton<TViewManager>(sp => sp.GetRequiredService<TViewImplementation>());
        services.TryAddSingleton<TWindowManager, TWindowImplementation>();
    }
}
