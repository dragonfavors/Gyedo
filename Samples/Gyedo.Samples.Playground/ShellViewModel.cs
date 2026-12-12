using CommunityToolkit.Mvvm.Input;

namespace Gyedo.Samples.Playground;

public interface ILesson : IScreen
{
    string Hint { get; }
    Journal Journal { get; }
}

// 메뉴 자체도 실습과 같은 OneActive를 사용합니다. 각 실습의 상태는 탭을 오가도 유지됩니다.
public partial class ShellViewModel(IEnumerable<ILesson> lessons, IWindowManager windows)
    : Conductor<ILesson>.Collection.OneActive
{
    protected override async Task OnInitialActivatedAsync(CancellationToken cancellationToken)
    {
        this.DisplayName = "Gyedo Playground";
        this.DisposeChildren = false; // DI가 소유한 실습 화면은 호스트가 폐기합니다.
        foreach (ILesson lesson in lessons)
            await this.AddItemAsync(lesson);
        await this.ActivateItemAsync(this.Items[0]);
    }

    [RelayCommand]
    private async Task NavigateAsync(ILesson lesson)
    {
        if (lesson != null && lesson != this.ActiveItem)
            await this.ActivateItemAsync(lesson);
    }

    [RelayCommand]
    private Task ShowSourceAsync() => windows.ShowDialogAsync(new SourceViewModel(this.ActiveItem), this);
}
