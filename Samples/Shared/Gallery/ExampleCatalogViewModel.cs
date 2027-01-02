using CommunityToolkit.Mvvm.Input;

namespace Gyedo.Samples.Gallery;

/// <summary>WPF는 화면 스택으로, Avalonia는 앱 내부 서비스로 이동합니다.</summary>
public delegate Task OpenPage(IScreen screen);

public sealed class Example
{
    public string Name { get; }
    public string Summary { get; }
    public string Guide { get; }
    public IAsyncRelayCommand OpenCommand { get; }
    public IAsyncRelayCommand ShowSourceCommand { get; }

    internal Example(string name, string summary, string guide,
        Func<Example, Task> openPage, Func<Task> showSource)
    {
        this.Name = name;
        this.Summary = summary;
        this.Guide = guide;
        this.OpenCommand = new AsyncRelayCommand(() => openPage(this));
        this.ShowSourceCommand = new AsyncRelayCommand(showSource);
    }
}

public sealed class ExampleCatalogViewModel : Screen
{
    public IReadOnlyList<Example> Examples { get; }

    public ExampleCatalogViewModel(IEnumerable<Example> examples)
    {
        this.DisplayName = "예제 모음";
        this.Examples = examples.ToArray();
    }
}
