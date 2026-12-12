using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Windows;

namespace Gyedo.Samples.Playground;

public partial class DialogsViewModel : Screen, ILesson
{
    private readonly IWindowManager windows;
    public string Hint => "메모를 수정한 뒤 취소해 보세요. 창을 닫기 전에 변경 사항을 버릴지 묻습니다.";
    public Journal Journal { get; } = new();

    [ObservableProperty] private string memo = "아침 일찍 일출을 보고, 해안길을 천천히 걷기.";
    [ObservableProperty] private string result = "이 실습에서 저장한 메모는 앱을 닫을 때까지 유지됩니다.";

    public DialogsViewModel(IWindowManager windows)
    {
        this.DisplayName = "대화상자";
        this.windows = windows;
    }

    [RelayCommand]
    private async Task EditAsync()
    {
        var editor = new MemoViewModel(this.Memo, this.windows, this.Journal);
        this.Journal.Write(nameof(IWindowManager.ShowDialogAsync), "메모 편집 창을 열고 결과를 기다립니다.");
        bool? saved = await this.windows.ShowDialogAsync(editor);
        if (saved == true) this.Memo = editor.Draft.Trim();
        this.Result = saved == true ? "저장했습니다. 편집 결과가 true로 돌아왔습니다." : "편집을 취소해 원래 메모를 유지했습니다.";
        this.Journal.Write(nameof(IWindowManager.ShowDialogAsync), this.Result);
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        MessageBoxResult answer = await this.windows.ShowMessageBoxAsync(
            "여행 메모를 지울까요?", "메모 삭제", MessageBoxButton.YesNo,
            defaultResult: MessageBoxResult.No,
            buttonLabels: new Dictionary<MessageBoxResult, string> { [MessageBoxResult.Yes] = "삭제", [MessageBoxResult.No] = "취소" });
        if (answer == MessageBoxResult.Yes) this.Memo = "";
        this.Result = answer == MessageBoxResult.Yes ? "메모를 지웠습니다." : "삭제를 취소했습니다.";
        this.Journal.Write(nameof(IWindowManager.ShowMessageBoxAsync), $"{answer} · {this.Result}");
    }
}

public partial class MemoViewModel : Screen
{
    private readonly string original;
    private readonly IWindowManager windows;
    private readonly Journal journal;
    private bool saving;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string draft;

    public MemoViewModel(string memo, IWindowManager windows, Journal journal)
    {
        this.DisplayName = "여행 메모 편집";
        this.original = this.draft = memo;
        this.windows = windows;
        this.journal = journal;
    }

    private bool CanSave => !string.IsNullOrWhiteSpace(this.Draft);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        this.saving = true;
        this.journal.Write(nameof(RequestCloseAsync), "저장 버튼에서 true를 전달했습니다.");
        await this.RequestCloseAsync(true);
    }

    [RelayCommand]
    private Task CancelAsync() => this.RequestCloseAsync(false);

    public override async Task<bool> CanCloseAsync()
    {
        if (this.saving || this.original == this.Draft) return true;
        var answer = await this.windows.ShowMessageBoxAsync(
            "수정한 내용을 버리고 닫을까요?", "저장하지 않은 메모", MessageBoxButton.YesNo,
            defaultResult: MessageBoxResult.No,
            buttonLabels: new Dictionary<MessageBoxResult, string> { [MessageBoxResult.Yes] = "버리기", [MessageBoxResult.No] = "계속 편집" });
        bool discard = answer == MessageBoxResult.Yes;
        this.journal.Write(nameof(CanCloseAsync), discard ? "닫기를 허용했습니다." : "닫기를 거절해 편집 창을 유지합니다.");
        return discard;
    }
}
