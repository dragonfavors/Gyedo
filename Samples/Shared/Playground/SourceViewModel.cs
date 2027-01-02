using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Gyedo.Samples.Playground;

public partial class SourceViewModel : Screen
{
    public List<string> Files { get; } = new();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Explanation))]
    private string selectedFile;
    [ObservableProperty] private string source;

    public string Explanation => this.SelectedFile switch
    {
        "App.xaml" => "ApplicationLoader가 WPF 시작 시 Bootstrapper를 호출합니다. g는 Gyedo의 XAML 접두사입니다.",
        "App.axaml" => "FluentTheme과 공용 스타일을 앱에 연결합니다. App.axaml.cs에서 Gyedo를 시작합니다.",
        "App.axaml.cs" => "실행 환경에 맞는 화면을 제공하는 공통 Bootstrapper를 시작합니다.",
        "SampleServices.cs" => "두 UI의 실습과 예제, 검증기와 탐색 서비스를 한 곳에 등록합니다.",
        "GalleryBootstrapper.cs" => "공통 예제를 현재 플랫폼의 화면 표시 방식에 연결합니다.",
        "App.xaml.cs" => "기본 시작과 --custom-startup을 선택합니다.",
        "ShellViewModel.cs" => "화면 상태와 사용자가 실행할 명령을 정의합니다.",
        "ShellView.xaml" or "ShellView.axaml" => "현재 예제의 ViewModel을 화면에 연결합니다.",
        "Journal.cs" => "실습별로 최근 100건을 보관합니다. ObservableCollection이 바뀌면 화면도 기록을 갱신합니다.",
        "JourneyViewModel.cs" => "VisitAsync에서 전환을 요청합니다. PlaceViewModel의 각 수명주기 메서드가 호출 횟수와 기록을 갱신합니다.",
        "MessagingViewModel.cs" => "IRecipient<Postcard>를 구현한 Mailbox가 메시지를 받습니다. Send에서 사용한 메신저에 따라 수신자가 달라집니다.",
        "DialogsViewModel.cs" => "EditAsync가 편집 결과를 기다립니다. MemoViewModel.CanCloseAsync에서 닫기를 거절할 수 있습니다.",
        "FormViewModel.cs" => "TripValidator가 값을 검사합니다. 오류 상태가 바뀌면 등록 명령의 CanExecute 조건을 다시 확인합니다.",
        "DispatchViewModel.cs" => "RunAsync에서 작업을 모두 요청한 뒤 Task.WhenAll로 완료를 기다립니다. Mark가 실제 호출 순서를 기록합니다.",
        _ when this.SelectedFile?.EndsWith(".cs", StringComparison.Ordinal) == true => "실행 중인 예제의 C# 소스입니다.",
        _ => "화면의 Binding과 명령이 ViewModel에 연결되는 과정을 살펴보세요."
    };

    private readonly Func<string, string> readSource;

    internal SourceViewModel(string title, IEnumerable<string> files, Func<string, string> readSource)
    {
        this.DisplayName = $"{title} · 예제 소스";
        this.readSource = readSource;
        this.Files.AddRange(files);
        this.SelectedFile = this.Files[0];
    }

    partial void OnSelectedFileChanged(string value)
    {
        if (value != null) this.Source = this.readSource(value);
    }

    [RelayCommand]
    private Task DoneAsync() => this.RequestCloseAsync();
}
