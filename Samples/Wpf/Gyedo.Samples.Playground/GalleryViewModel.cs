using CommunityToolkit.Mvvm.Input;

namespace Gyedo.Samples.Gallery;

/// <summary>첫 실습을 보존하고 예제 목록과 상세 화면을 한 창 안에서 전환합니다.</summary>
public sealed partial class GalleryViewModel : Conductor<IScreen>.StackNavigation
{
    private readonly Playground.ShellViewModel home;

    public GalleryViewModel(Playground.ShellViewModel home)
    {
        this.home = home;
        this.DisplayName = "Gyedo Playground";
        this.DisposeChildren = false;
        this.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != nameof(this.ActiveItem)) return;
            this.OnPropertyChanged(nameof(this.IsHome));
            this.BackCommand.NotifyCanExecuteChanged();
        };
    }

    public bool IsHome => this.ActiveItem == this.home;
    private bool CanGoBack => this.ActiveItem != null && !this.IsHome;

    protected override Task OnInitialActivatedAsync(CancellationToken cancellationToken) =>
        this.ActivateItemAsync(this.home);

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private Task BackAsync() => this.GoBackAsync();
}
