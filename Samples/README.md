# Gyedo 샘플

같은 실습을 WPF와 Avalonia에서 실행할 수 있습니다. [Shared](Shared)의 C# 코드는 각 샘플의 프로젝트에 링크됩니다. UI와 시작점은 [Wpf](Wpf)와 [Avalonia](Avalonia)에 있습니다.

## 실행

.NET 11 SDK로 저장소 루트에서 실행합니다. 두 앱 모두 오른쪽의 실시간 기록과 코드 보기로 동작을 추적할 수 있습니다.

```powershell
dotnet run --project Samples/Avalonia/Gyedo.Samples.Avalonia.Playground
dotnet run --project Samples/Wpf/Gyedo.Samples.Playground
```

Windows에서는 [샘플 솔루션](Gyedo.Samples.sln)에서 시작 프로젝트를 선택합니다. Avalonia와 공통 프로젝트만 빌드하려면 `dotnet build Samples/Gyedo.Avalonia.slnf`를 사용합니다.

| 실습 | WPF | Avalonia | 공통 코드 |
|---|---|---|---|
| 수명주기, 메시징, 대화상자, 입력 검증, 디스패처와 소스 보기 | [Playground](Wpf/Gyedo.Samples.Playground) | [Playground](Avalonia/Gyedo.Samples.Avalonia.Playground) | [C#](Shared/Playground) |
| 속성 알림과 명령으로 인사 메시지 표시 | [Hello](Wpf/Gyedo.Samples.Hello) | [Hello](Avalonia/Gyedo.Samples.Avalonia.Hello) | [C#](Shared/Hello) |
| 모달 창에서 입력하고 결과 반환 | [HelloDialog](Wpf/Gyedo.Samples.HelloDialog) | [HelloDialog](Avalonia/Gyedo.Samples.Avalonia.HelloDialog) | [C#](Shared/HelloDialog) |
| 직접 구성한 Generic Host와 VM 이름 접미사 변경 | [CustomStartup](Wpf/Gyedo.Samples.CustomStartup) | [CustomStartup](Avalonia/Gyedo.Samples.Avalonia.CustomStartup) | [C#](Shared/CustomStartup) |
| OneActive와 탭 선택 연결 | [TabNavigation](Wpf/Gyedo.Samples.TabNavigation) | [TabNavigation](Avalonia/Gyedo.Samples.Avalonia.TabNavigation) | [C#](Shared/TabNavigation) |
| 서비스와 화면 팩터리를 통한 탐색 | [NavigationController](Wpf/Gyedo.Samples.NavigationController) | [NavigationController](Avalonia/Gyedo.Samples.Avalonia.NavigationController) | [C#](Shared/NavigationController) |
| 목록에서 선택한 항목의 이름 변경, 추가, 삭제 | [MasterDetail](Wpf/Gyedo.Samples.MasterDetail) | [MasterDetail](Avalonia/Gyedo.Samples.Avalonia.MasterDetail) | [C#](Shared/MasterDetail) |
| FluentValidation을 사용한 입력 검증 | [ModelValidation](Wpf/Gyedo.Samples.ModelValidation) | [ModelValidation](Avalonia/Gyedo.Samples.Avalonia.ModelValidation) | [C#](Shared/ModelValidation) |
| View 이름 규칙 재정의 | [OverridingViewManager](Wpf/Gyedo.Samples.OverridingViewManager) | [OverridingViewManager](Avalonia/Gyedo.Samples.Avalonia.OverridingViewManager) | [C#](Shared/OverridingViewManager) |
| 디자인 타임 데이터와 미리보기 | [DesignMode](Wpf/Gyedo.Samples.DesignMode) | [DesignMode](Avalonia/Gyedo.Samples.Avalonia.DesignMode) | [C#](Shared/DesignMode) |
| 목록·댓글 탐색과 메신저 요청. 실시간 조회에는 Reddit API 접근이 필요합니다. | [RedditBrowser](Wpf/Gyedo.Samples.RedditBrowser) | [RedditBrowser](Avalonia/Gyedo.Samples.Avalonia.RedditBrowser) | [C#](Shared/RedditBrowser) |

## 구조

- [화면 전환](Shared/Playground/Lessons/JourneyViewModel.cs)에서 같은 `Screen`과 `Conductor`가 두 UI의 여행지를 관리합니다.
- [대화상자](Shared/Playground/Lessons/DialogsViewModel.cs)는 `IWindowService`를 주입받습니다. WPF와 Avalonia에 있는 창 구현이 저장과 취소 결과를 돌려줍니다.
- [샘플 테스트](Tests/Gyedo.Samples.Tests)는 외부 API 응답을 대체해 페이지 이동과 검증 규칙을 확인합니다.
