using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gyedo;

namespace Company.GyedoAvalonia1.Pages;

public partial class ShellViewModel : Screen
{
    private readonly IWindowService windows;
    private readonly IInAppWindowService inApp;
    [ObservableProperty] private string result = "";

    public ShellViewModel(IWindowService windows, IInAppWindowService inApp)
    {
        this.DisplayName = "Gyedo Project";
        this.windows = windows;
        this.inApp = inApp;
    }

    [RelayCommand]
    private Task PlatformAsync() => this.AskAsync(this.windows, "Platform");

    [RelayCommand]
    private Task InAppAsync() => this.AskAsync(this.inApp, "In-app");

    private async Task AskAsync(IWindowService service, string title)
    {
        bool answer = await service.ConfirmAsync("Continue?", title, "Yes", "No");
        this.Result = $"{title} · {(answer ? "Yes" : "No")}";
    }
}
