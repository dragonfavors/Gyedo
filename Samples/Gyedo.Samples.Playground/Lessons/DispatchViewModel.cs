using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Gyedo.Samples.Playground;

public partial class DispatchViewModel : Screen, ILesson
{
    public string Hint => "두 방식으로 작업을 실행해 요청 순서와 실제 실행 순서를 비교해 보세요.";
    public Journal Journal { get; } = new();
    public WorkItem[] Jobs { get; } =
    [
        new(1, "사진 캐시 정리", DispatchPriority.Lowest),
        new(2, "지도 미리 보기", DispatchPriority.Low),
        new(3, "여행지 목록", DispatchPriority.Middle),
        new(4, "표지 그리기", DispatchPriority.High),
        new(5, "저장 완료 알림", DispatchPriority.Highest)
    ];

    [ObservableProperty] private string result = "아래에서 실행 방식을 선택하세요.";

    public DispatchViewModel() => this.DisplayName = "디스패처";

    [RelayCommand]
    private async Task RunAsync(string method)
    {
        int order = 0;
        bool queue = method == nameof(Execute.InvokeAsync);
        this.Journal.Write(method, $"UI 스레드에서 낮은 우선순위부터 작업 {this.Jobs.Length}개를 요청합니다.");
        var pending = new List<Task>();
        foreach (WorkItem job in this.Jobs)
        {
            job.Order = null;
            void Mark()
            {
                job.Order = ++order;
                this.Journal.Write(job.Priority.ToString(), $"{order}번째 · {job.Name}");
            }
            // 한꺼번에 요청해야 대기열에서 우선순위를 비교할 수 있습니다.
            pending.Add(queue ? Execute.InvokeAsync(Mark, job.Priority) : Execute.RunAsync(Mark, job.Priority));
        }
        await Task.WhenAll(pending);
        this.Result = queue
            ? "InvokeAsync는 대기열에 쌓인 작업 중 높은 우선순위를 먼저 실행했습니다."
            : "RunAsync는 이미 UI 스레드에 있어 요청한 순서대로 바로 실행했습니다.";
    }
}

public partial class WorkItem(int requestOrder, string name, DispatchPriority priority) : ObservableObject
{
    public string Name { get; } = name;
    public int RequestOrder { get; } = requestOrder;
    public DispatchPriority Priority { get; } = priority;
    [ObservableProperty] private int? order;
}
