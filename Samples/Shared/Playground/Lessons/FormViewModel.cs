using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Gyedo.Samples.Playground;

public partial class FormViewModel : Screen, ILesson
{
    public string Hint => "여행 이름을 지우거나 기간을 31일로 바꾸고 등록 버튼을 확인해 보세요.";
    public Journal Journal { get; } = new();

    [ObservableProperty] private string title = "제주 해안 산책";
    [ObservableProperty] private string days = "3";
    [ObservableProperty] private string lastTrip = "등록한 일정이 없습니다.";

    public FormViewModel(IModelValidator<FormViewModel> validator) : base(validator)
    {
        this.DisplayName = "입력 검증";
    }

    protected override async Task OnInitialActivatedAsync(CancellationToken cancellationToken)
    {
        await this.ValidateAsync();
        this.Journal.Write(nameof(ValidateAsync), "두 입력값을 검사했습니다. 편집하면 해당 항목만 다시 검사합니다.");
    }

    protected override void OnValidationStateChanged(IEnumerable<string> changedProperties)
    {
        base.OnValidationStateChanged(changedProperties);
        this.RegisterCommand.NotifyCanExecuteChanged();
        var inputs = changedProperties.Where(name => name is nameof(Title) or nameof(Days));
        string fields = string.Join(", ", inputs.Select(name => name == nameof(Title) ? "여행 이름" : "기간"));
        if (fields.Length == 0) return;
        this.Journal.Write(nameof(OnValidationStateChanged), $"{fields} 검사 완료 · " +
            (this.HasErrors ? "오류가 있어 등록할 수 없습니다." : "등록할 수 있습니다."));
    }

    private bool CanRegister => !this.HasErrors;

    [RelayCommand(CanExecute = nameof(CanRegister))]
    private async Task RegisterAsync()
    {
        if (!await this.ValidateAsync()) return;
        this.LastTrip = $"{this.Title.Trim()} · {this.Days.Trim()}일";
        this.Journal.Write(nameof(RegisterAsync), $"{this.LastTrip} 일정을 등록했습니다.");
    }

    [RelayCommand]
    private void FillInvalid()
    {
        this.Title = "";
        this.Days = "31";
    }

    [RelayCommand]
    private void FillExample()
    {
        this.Title = "부산 야경 여행";
        this.Days = "2";
    }
}

public sealed class TripValidator : IModelValidator<FormViewModel>
{
    private FormViewModel form;

    public void Initialize(object subject) => this.form = (FormViewModel)subject;

    private IEnumerable<string> Errors(string property) => property switch
    {
        nameof(FormViewModel.Title) when string.IsNullOrWhiteSpace(this.form.Title) || this.form.Title.Trim().Length is < 2 or > 24
            => ["이름은 앞뒤 공백을 빼고 2~24자로 입력하세요."],
        nameof(FormViewModel.Days) when !int.TryParse(this.form.Days, out int days) || days is < 1 or > 30
            => ["1부터 30 사이의 정수를 입력하세요."],
        _ => null
    };

    public Task<IEnumerable<string>> ValidatePropertyAsync(string propertyName) =>
        Task.FromResult(this.Errors(propertyName));

    public Task<Dictionary<string, IEnumerable<string>>> ValidateAllPropertiesAsync() =>
        Task.FromResult(new Dictionary<string, IEnumerable<string>>
        {
            [nameof(FormViewModel.Title)] = this.Errors(nameof(FormViewModel.Title)),
            [nameof(FormViewModel.Days)] = this.Errors(nameof(FormViewModel.Days))
        });
}
