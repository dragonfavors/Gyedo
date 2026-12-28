using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;

namespace Gyedo;

// 앱이 교체한 IWindowManager도 같은 공통 계약으로 사용합니다.
internal sealed class WpfWindowService(IWindowManager windows) : IWindowService
{
    public Task ShowWindowAsync(object viewModel, object ownerViewModel = null) =>
        windows.ShowWindowAsync(viewModel, ownerViewModel);

    public Task<bool?> ShowDialogAsync(object viewModel, object ownerViewModel = null) =>
        windows.ShowDialogAsync(viewModel, ownerViewModel);

    public Task ShowMessageBoxAsync(string message, string title = "") =>
        windows.ShowMessageBoxAsync(message, title);

    public async Task<bool> ConfirmAsync(string message, string title = "", string accept = "확인", string cancel = "취소") =>
        await windows.ShowMessageBoxAsync(message, title, MessageBoxButton.YesNo, defaultResult: MessageBoxResult.No,
            buttonLabels: new Dictionary<MessageBoxResult, string>
            {
                [MessageBoxResult.Yes] = accept,
                [MessageBoxResult.No] = cancel
            }) == MessageBoxResult.Yes;
}
