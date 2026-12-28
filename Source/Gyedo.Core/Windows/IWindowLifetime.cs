using System.Threading.Tasks;

namespace Gyedo;

/// <summary>앱 종료 전 열린 창의 종료 허용 여부와 정리 완료를 확인합니다.</summary>
public interface IWindowLifetime
{
    /// <summary>하나라도 거절하면 false를 반환하고 앱을 유지합니다.</summary>
    Task<bool> CloseAllAsync();
}
