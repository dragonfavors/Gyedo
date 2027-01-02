using CommunityToolkit.Mvvm.Messaging;
using System.Threading.Tasks;
using Gyedo.Samples.RedditBrowser.Messages;
using System;

namespace Gyedo.Samples.RedditBrowser.Pages;

public class ShellViewModel : Conductor<IScreen>.Collection.OneActive, IRecipient<OpenSubredditRequest>, IDisposable
{
    private readonly ISubredditViewModelFactory subredditViewModelFactory;

    public TaskbarViewModel Taskbar { get; }

    public ShellViewModel(TaskbarViewModel taskbarViewModel, ISubredditViewModelFactory subredditViewModelFactory)
    {
        this.DisplayName = "Reddit Browser";

        this.Taskbar = taskbarViewModel;
        this.subredditViewModelFactory = subredditViewModelFactory;
    }

    // 닫힌 화면도 수신하는 AlwaysMessenger는 예제의 DI 범위를 폐기할 때 해제합니다.
    public void Dispose() => this.AlwaysMessenger.UnregisterAll(this);

    public void Receive(OpenSubredditRequest message) => message.Reply(this.OpenSubredditAsync(message));

    private async Task<bool> OpenSubredditAsync(OpenSubredditRequest message)
    {
        try
        {
            SubredditViewModel item = this.subredditViewModelFactory.CreateSubredditViewModel();
            item.Subreddit = message.Subreddit;
            item.SortMode = message.SortMode;
            return await this.ActivateItemAsync(item);
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception exception)
        {
            Gyedo.Logging.LogManager.GetLogger(this.GetType()).Error(exception);
            return false;
        }
    }
}

public interface ISubredditViewModelFactory
{
    SubredditViewModel CreateSubredditViewModel();
}
