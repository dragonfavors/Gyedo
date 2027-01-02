using System.Threading.Tasks;

namespace Gyedo;

/// <summary>UI 프레임워크 참조 없이 ViewModel에서 창과 대화상자를 요청합니다.</summary>
public interface IWindowService
{
    /// <summary>화면 활성화가 끝나면 창을 표시합니다.</summary>
    Task ShowWindowAsync(object viewModel, object ownerViewModel = null);

    /// <summary>모달 창이 닫힐 때까지 기다리고 RequestCloseAsync 결과를 반환합니다.</summary>
    Task<bool?> ShowDialogAsync(object viewModel, object ownerViewModel = null);

    /// <summary>알림을 표시하고 사용자가 닫을 때까지 기다립니다.</summary>
    Task ShowMessageBoxAsync(string message, string title = "");

    /// <summary>사용자가 확인을 선택했을 때만 true를 반환합니다.</summary>
    Task<bool> ConfirmAsync(string message, string title = "", string accept = "확인", string cancel = "취소");
}

/// <summary>데스크톱에서도 현재 앱 화면 안에서 페이지와 대화상자를 엽니다.</summary>
public interface IInAppWindowService : IWindowService
{
    /// <summary>현재 페이지나 대화상자를 닫습니다. 첫 화면이거나 종료가 거절되면 false를 반환합니다.</summary>
    Task<bool> GoBackAsync();
}
