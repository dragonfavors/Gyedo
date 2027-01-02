using Microsoft.Extensions.DependencyInjection;

namespace Gyedo.Samples.Gallery;

/// <summary>예제의 상태와 DI 서비스는 페이지를 연 동안만 유지합니다.</summary>
public sealed class ExamplePageViewModel : Conductor<IScreen>
{
    private readonly IServiceScopeFactory scopes;
    private readonly Func<IServiceProvider, Task<IScreen>> create;
    private AsyncServiceScope? visit;

    public Example Example { get; }

    internal ExamplePageViewModel(Example example, IServiceScopeFactory scopes, Func<IServiceProvider, Task<IScreen>> create)
    {
        this.Example = example;
        this.scopes = scopes;
        this.create = create;
        this.DisplayName = example.Name;
        this.DisposeChildren = false;
    }

    protected override async Task OnInitialActivatedAsync(CancellationToken cancellationToken)
    {
        var scope = this.scopes.CreateAsyncScope();
        try
        {
            var screen = await this.create(scope.ServiceProvider);
            cancellationToken.ThrowIfCancellationRequested();
            await this.ActivateItemAsync(screen);
            this.visit = scope;
        }
        catch
        {
            await scope.DisposeAsync();
            throw;
        }
    }

    public override Task<bool> CloseItemAsync(IScreen item) =>
        item != null && ReferenceEquals(item, this.ActiveItem) ? this.RequestCloseAsync() : base.CloseItemAsync(item);

    protected override async Task OnClosedAsync()
    {
        await base.OnClosedAsync();
        if (this.visit is { } scope)
        {
            await scope.DisposeAsync();
            this.visit = null;
        }
    }
}
