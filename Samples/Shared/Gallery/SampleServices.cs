using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using FluentValidation;
using Gyedo.Samples.HelloDialog;
using Gyedo.Samples.ModelValidation;
using Gyedo.Samples.ModelValidation.Pages;
using Gyedo.Samples.NavigationController;
using Gyedo.Samples.NavigationController.Pages;
using Gyedo.Samples.Playground;
using Gyedo.Samples.RedditBrowser.Pages;
using Gyedo.Samples.RedditBrowser.RedditApi;
using Microsoft.Extensions.DependencyInjection;
using Navigation = Gyedo.Samples.NavigationController.NavigationController;

namespace Gyedo.Samples.Gallery;

public static class SampleServices
{
    public const string Greeting = "MainVM은 생성자로 받은 IConfiguration을 통해 Generic Host의 이 문구를 읽습니다.";

    public static void AddPlayground(this IServiceCollection services, Assembly views, bool liveReddit = false)
    {
        services.AddSingleton(new SampleSources(views));
        services.AddSingleton<Playground.ShellViewModel>();
        services.AddSingleton<ExampleCatalogViewModel>();
        services.AddSingleton<ILesson, JourneyViewModel>();
        services.AddSingleton<ILesson, MessagingViewModel>();
        services.AddSingleton<ILesson, DialogsViewModel>();
        services.AddSingleton<ILesson, FormViewModel>();
        services.AddSingleton<ILesson, DispatchViewModel>();
        services.AddTransient<IModelValidator<FormViewModel>, TripValidator>();

        services.AddSingleton<IDialogFactory, DialogFactory>();
        services.AddTransient<TabNavigation.Page1ViewModel>();
        services.AddTransient<TabNavigation.Page2ViewModel>();
        services.AddTransient<UserViewModel>();
        services.AddTransient(typeof(IModelValidator<>), typeof(FluentModelValidator<>));
        services.AddTransient<IValidator<UserViewModel>, UserViewModelValidator>();

        services.AddScoped<Navigation>();
        services.AddScoped<INavigationController>(sp => sp.GetRequiredService<Navigation>());
        services.AddTransient<HeaderViewModel>();
        services.AddScoped<Func<Page1ViewModel>>(sp => () => new Page1ViewModel(sp.GetRequiredService<INavigationController>()));
        services.AddScoped<Func<Page2ViewModel>>(sp => () => new Page2ViewModel(sp.GetRequiredService<INavigationController>()));

        if (!liveReddit) services.AddSingleton<IRedditApi, ExampleRedditApi>();
        services.AddSingleton<IRedditClient, RedditClient>();
        services.AddTransient<TaskbarViewModel>();
        services.AddSingleton<ISubredditViewModelFactory, SubredditFactory>();
        services.AddSingleton<IPostCommentsViewModelFactory, CommentsFactory>();

        // 등록 순서가 두 앱의 메뉴 순서입니다. 한 번 열 때마다 새 예제 화면을 만듭니다.
        services.AddExample<Hello.ShellViewModel>(nameof(Hello), "Hello", "입력과 명령 활성화",
            "이름을 입력하면 Say Hello 버튼이 활성화됩니다. 이름을 지워서 다시 비활성화되는지 확인하세요.");
        services.AddExample<HelloDialog.ShellViewModel>(nameof(HelloDialog), "Hello Dialog", "대화상자의 결과 받기",
            "Show Dialog를 눌러 이름을 저장한 뒤, 이번에는 취소해서 결과가 어떻게 달라지는지 비교하세요.");
        services.AddExample<TabNavigation.ShellViewModel>(nameof(TabNavigation), "Tab Navigation", "탭 전환과 화면 수명",
            "두 탭을 번갈아 선택하고 각 페이지의 활성화 상태가 어떻게 바뀌는지 확인하세요.");
        services.AddExample<MasterDetail.ShellViewModel>(nameof(MasterDetail), "Master Detail", "목록과 선택 항목 편집",
            "직원을 선택하고 이름을 수정하세요. Hire Employee로 추가하고 Fire로 삭제할 수 있습니다.");
        services.AddExample<NavigationController.Pages.ShellViewModel>(nameof(NavigationController), "Navigation Controller",
            "서비스를 통한 화면 이동",
            "본문과 상단 메뉴에서 각각 두 번째 페이지로 이동하세요. 이동을 요청한 위치가 표시됩니다.", async (sp, model) =>
            {
                var navigation = sp.GetRequiredService<Navigation>();
                navigation.Delegate = model;
                await navigation.NavigateToPage1Async();
            });
        services.AddExample<ModelValidation.Pages.ShellViewModel>(nameof(ModelValidation), "Model Validation", "입력 검증과 오류 표시",
            "이메일과 나이에 잘못된 값을 입력한 뒤 수정하세요. 자동 검증이 제출 버튼에 미치는 영향을 확인하세요.");
        services.AddExample<DesignMode.ShellViewModel>(nameof(DesignMode), "Design Mode", "디자인용 데이터 연결",
            "디자이너 전용 데이터와 직접 생성한 데이터가 각 화면에 어떻게 표시되는지 비교하세요.");
        services.AddExample<OverridingViewManager.ShellViewModel>(nameof(OverridingViewManager), "Custom ViewManager", "View 탐색 규칙 교체",
            "ShellViewModel을 이름이 다른 CustomView에 연결했습니다. 코드에서 CustomViewManager의 탐색 규칙을 확인하세요.");
        services.AddExample<CustomStartup.MainVM>(nameof(CustomStartup), "Custom Startup", "Generic Host 직접 구성",
            "호스트에서 전달한 설정값을 확인하세요. 데스크톱에서 --custom-startup으로 실행하면 이 화면부터 시작합니다.");
        services.AddExample<RedditBrowser.Pages.ShellViewModel>(nameof(RedditBrowser), "Reddit Browser", "메시지와 비동기 요청 응답",
            "dotnet을 입력하고 Open을 누른 뒤 게시물과 댓글을 열어 보세요. 기본으로 로컬 예제 데이터를 사용합니다.");
    }

    private static void AddExample<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>(
        this IServiceCollection services, string folder, string name, string summary, string guide,
        Func<IServiceProvider, T, Task> prepare = null) where T : class, IScreen
    {
        services.AddScoped<T>();
        services.AddSingleton(sp => new Example(name, summary, guide,
            example => sp.GetRequiredService<OpenPage>()(new ExamplePageViewModel(
                example, sp.GetRequiredService<IServiceScopeFactory>(), async scope =>
                {
                    var screen = scope.GetRequiredService<T>();
                    screen.DisplayName = name;
                    if (prepare != null) await prepare(scope, screen);
                    return screen;
                })),
            () =>
            {
                var source = sp.GetRequiredService<SampleSources>().ForExample(folder, name);
                return sp.GetRequiredService<IWindowService>().ShowDialogAsync(source);
            }));
    }

    private sealed class DialogFactory : IDialogFactory
    {
        public Dialog1ViewModel CreateDialog1() => new();
    }

    private sealed class SubredditFactory(IRedditClient client, IPostCommentsViewModelFactory comments,
        Func<Uri, Task> openUri = null) : ISubredditViewModelFactory
    {
        public SubredditViewModel CreateSubredditViewModel() => new(new PostsViewModel(client, openUri), comments);
    }

    private sealed class CommentsFactory(IRedditClient client) : IPostCommentsViewModelFactory
    {
        public PostCommentsViewModel CreatePostCommentsViewModel() => new(client);
    }
}
