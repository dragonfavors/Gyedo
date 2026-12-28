using System.IO;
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
        "App.axaml.cs" => "Avalonia 데스크톱 수명에 Bootstrapper를 연결하고 첫 창을 엽니다.",
        "Bootstrapper.cs" => "Microsoft DI에 실습 화면과 검증기를 등록합니다. 등록 순서가 메뉴의 순서입니다.",
        "ShellViewModel.cs" => "OneActive가 여러 실습 중 한 화면만 활성화합니다. 메뉴를 누르면 NavigateAsync에서 화면을 바꿉니다.",
        "ShellView.xaml" or "ShellView.axaml" => "g:View.Model에 현재 ViewModel을 연결하면 Gyedo가 이름이 맞는 View를 찾아 표시합니다.",
        "Journal.cs" => "실습별로 최근 100건을 보관합니다. ObservableCollection이 바뀌면 화면도 기록을 갱신합니다.",
        "JourneyViewModel.cs" => "VisitAsync에서 전환을 요청합니다. PlaceViewModel의 각 수명주기 메서드가 호출 횟수와 기록을 갱신합니다.",
        "MessagingViewModel.cs" => "IRecipient<Postcard>를 구현한 Mailbox가 메시지를 받습니다. Send에서 사용한 메신저에 따라 수신자가 달라집니다.",
        "DialogsViewModel.cs" => "EditAsync가 편집 결과를 기다립니다. MemoViewModel.CanCloseAsync에서 닫기를 거절할 수 있습니다.",
        "FormViewModel.cs" => "TripValidator가 값을 검사합니다. 오류 상태가 바뀌면 등록 명령의 CanExecute 조건을 다시 확인합니다.",
        "DispatchViewModel.cs" => "RunAsync에서 작업을 모두 요청한 뒤 Task.WhenAll로 완료를 기다립니다. Mark가 실제 호출 순서를 기록합니다.",
        _ => "View의 Binding이 ViewModel의 공개 속성과 명령을 연결합니다. 버튼의 Command와 입력값의 연결을 살펴보세요."
    };

    public SourceViewModel(ILesson lesson)
    {
        this.DisplayName = $"{lesson.DisplayName} · 예제 소스";
        bool avalonia = typeof(SourceViewModel).Assembly.GetManifestResourceNames().Contains("Source.App.axaml");
        string extension = avalonia ? ".axaml" : ".xaml";
        string type = lesson.GetType().Name;
        this.Files.Add(type + ".cs");
        this.Files.Add(type.Replace("ViewModel", "View") + extension);
        if (lesson is JourneyViewModel) this.Files.Add("PlaceView" + extension);
        if (lesson is DialogsViewModel) this.Files.Add("MemoView" + extension);
        this.Files.AddRange(["ShellViewModel.cs", "ShellView" + extension, "Bootstrapper.cs", "App" + extension, "Journal.cs"]);
        if (avalonia) this.Files.Add("App.axaml.cs");
        this.SelectedFile = this.Files[0];
    }

    partial void OnSelectedFileChanged(string value)
    {
        if (value == null) return;
        using var stream = typeof(SourceViewModel).Assembly.GetManifestResourceStream("Source." + value);
        using var reader = new StreamReader(stream);
        this.Source = reader.ReadToEnd();
    }

    [RelayCommand]
    private Task DoneAsync() => this.RequestCloseAsync();
}
