# Gyedo Playground

여행 기록을 소재로 Gyedo와 CommunityToolkit.Mvvm의 동작을 살펴보는 Avalonia 데스크톱 앱입니다. .NET 11 SDK를 설치한 뒤 저장소 루트에서 실행하세요.

```powershell
dotnet run --project Samples/Avalonia/Gyedo.Samples.Avalonia.Playground
```

Visual Studio에서는 [샘플 솔루션](../../Gyedo.Avalonia.slnf)을 열고 `Gyedo.Samples.Avalonia.Playground`를 시작 프로젝트로 선택합니다.

![제주 화면의 수명주기 호출 횟수와 실시간 기록](preview.png)

## 실습 순서

오른쪽 **실시간 기록**에는 현재 실습의 최근 호출이 위에서부터 표시됩니다. **기록 지우기**는 해당 실습의 기록만 비웁니다. **코드 보기**에서 실행 중인 예제의 ViewModel과 AXAML을 열고 실제 호출과 대조해 보세요.

| 실습 | 해 볼 일 | 확인할 동작 |
|---|---|---|
| [화면 전환](../../Shared/Playground/Lessons/JourneyViewModel.cs) | 시작 직후 부산을 열고 제주로 돌아옵니다. 제주를 닫고 다시 엽니다. | 처음 돌아오면 초기화 1회, 활성화 2회입니다. 닫았다 다시 열면 초기화가 2회로 늘어납니다. |
| [로딩 취소](Lessons/JourneyView.axaml) | 3초 로딩을 켜고 다른 여행지를 누른 뒤 전환을 취소합니다. | `CloseItemAsync`가 로딩 중인 화면에 취소를 알리고 이전 화면을 복구합니다. |
| [메시지](../../Shared/Playground/Lessons/MessagingViewModel.cs) | 세 버튼으로 엽서를 보낸 뒤 상태를 바꾸고 한 번 더 보냅니다. | `Messenger`는 활성 화면, `LongMessenger`는 한 번 열려 아직 닫히지 않은 화면, `AlwaysMessenger`는 보관 중인 세 인스턴스가 받습니다. |
| [대화상자](../../Shared/Playground/Lessons/DialogsViewModel.cs) | 메모를 수정하고 취소 → 계속 편집 → 저장을 누릅니다. | `CanCloseAsync`가 닫기를 거절한 뒤, 저장하면 `ShowDialogAsync`가 `true`를 돌려줍니다. |
| [입력 검증](../../Shared/Playground/Lessons/FormViewModel.cs) | 오류 예시를 누르고 이름과 기간을 하나씩 고칩니다. | `IModelValidator`가 입력을 검사합니다. 마지막 오류가 사라지면 등록 명령을 실행할 수 있습니다. |
| [디스패처](../../Shared/Playground/Lessons/DispatchViewModel.cs) | 같은 작업 목록에 `InvokeAsync`와 `RunAsync`를 각각 실행합니다. | UI 스레드에서 다섯 작업을 함께 요청해 대기열의 우선순위와 즉시 실행 순서를 비교합니다. |

[Bootstrapper](../../Shared/Playground/Bootstrapper.cs)가 실습 화면을 DI에 등록하고, [ShellViewModel](../../Shared/Playground/ShellViewModel.cs)의 `OneActive`가 한 번에 하나씩 활성화합니다. [ShellView](ShellView.axaml)의 `g:View.Model`은 선택한 ViewModel에 맞는 View를 찾아 표시합니다. 메모와 실습 기록은 앱을 종료하면 사라집니다.
