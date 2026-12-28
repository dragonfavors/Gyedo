using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Gyedo.Samples.Playground;

public partial class JourneyViewModel : Conductor<PlaceViewModel>.Collection.OneActive, ILesson
{
    public string Hint => "부산을 열고 제주로 돌아와 초기화와 활성화 횟수를 비교해 보세요.";
    public Journal Journal { get; } = new();
    public IReadOnlyList<PlaceViewModel> Places { get; }

    [ObservableProperty] private bool slowLoading;
    [ObservableProperty] private PlaceViewModel loadingPlace;

    public JourneyViewModel()
    {
        this.DisplayName = "화면 전환";
        // 닫은 인스턴스도 보관해 다시 열 때의 초기화 횟수를 비교합니다.
        this.DisposeChildren = false;
        this.Places =
        [
            new("제주", "성산일출봉", this.Journal),
            new("부산", "광안대교", this.Journal),
            new("서울", "남산의 밤", this.Journal)
        ];
    }

    protected override Task OnInitialActivatedAsync(CancellationToken cancellationToken) =>
        this.ActivateItemAsync(this.Places[0]);

    [RelayCommand]
    private async Task VisitAsync(PlaceViewModel place)
    {
        if (place == null || place == this.ActiveItem) return;
        if (this.SlowLoading)
        {
            place.DelayNextActivation = true;
            this.LoadingPlace = place;
        }
        try
        {
            await this.ActivateItemAsync(place);
        }
        catch (OperationCanceledException)
        {
            this.Journal.Write(nameof(ActivateItemAsync), $"{place.DisplayName} 화면 전환을 취소했습니다.");
        }
        finally
        {
            this.LoadingPlace = null;
        }
    }

    // 전환이 진행 중이면 Gyedo가 해당 화면에 취소를 알리고 정리 완료를 기다립니다.
    [RelayCommand]
    private Task CancelVisitAsync() => this.CloseItemAsync(this.LoadingPlace);

    [RelayCommand]
    private Task ClosePlaceAsync() => this.CloseItemAsync(this.ActiveItem);
}

public partial class PlaceViewModel : Screen
{
    private readonly Journal journal;
    public string Landmark { get; }
    public bool DelayNextActivation { get; set; }
    public bool IsClosed => this.ScreenState == ScreenState.Closed;

    protected override Task OnStateChangedAsync(ScreenState previousState, ScreenState newState)
    {
        this.OnPropertyChanged(nameof(this.IsClosed));
        return Task.CompletedTask;
    }

    [ObservableProperty] private int initializations;
    [ObservableProperty] private int activations;
    [ObservableProperty] private int deactivations;
    [ObservableProperty] private int closures;

    public PlaceViewModel(string city, string landmark, Journal journal)
    {
        this.DisplayName = city;
        this.Landmark = landmark;
        this.journal = journal;
    }

    protected override Task OnInitialActivatedAsync(CancellationToken cancellationToken)
    {
        this.Initializations++;
        this.journal.Write(nameof(OnInitialActivatedAsync), $"{this.DisplayName} 화면을 초기화했습니다.");
        return Task.CompletedTask;
    }

    protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
    {
        if (this.DelayNextActivation)
        {
            this.DelayNextActivation = false;
            this.journal.Write(nameof(OnActivatedAsync), $"{this.DisplayName} 여행지를 불러오는 중입니다.");
            await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
        }
        this.Activations++;
        this.journal.Write(nameof(OnActivatedAsync), $"{this.DisplayName} 화면이 활성화됐습니다.");
    }

    protected override Task OnViewLoadedAsync()
    {
        this.journal.Write(nameof(OnViewLoadedAsync), $"{this.DisplayName}의 View가 로드됐습니다.");
        return Task.CompletedTask;
    }

    protected override Task OnDeactivatedAsync()
    {
        this.Deactivations++;
        this.journal.Write(nameof(OnDeactivatedAsync), $"{this.DisplayName} 화면이 비활성화됐습니다.");
        return Task.CompletedTask;
    }

    protected override Task OnClosedAsync()
    {
        this.Closures++;
        this.journal.Write(nameof(OnClosedAsync), $"{this.DisplayName} 화면을 닫고 View를 해제했습니다.");
        return Task.CompletedTask;
    }
}
