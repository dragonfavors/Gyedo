using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Gyedo.Samples.RedditBrowser.RedditApi;
using System;
using System.Diagnostics;

namespace Gyedo.Samples.RedditBrowser.Pages;

public partial class PostsViewModel : Screen
{
    public event EventHandler<PostCommentsOpenedEventArgs> PostCommentsOpened;

    private readonly IRedditClient client;

    [ObservableProperty]
    private string subreddit;
    [ObservableProperty]
    private SortMode sortMode;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanNext), nameof(CanPrev))]
    [NotifyCanExecuteChangedFor(nameof(NextCommand), nameof(PrevCommand))]
    public partial PostCollection PostCollection { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanOpenSelected), nameof(CanOpenSelectedComments))]
    [NotifyCanExecuteChangedFor(nameof(OpenSelectedCommand), nameof(OpenSelectedCommentsCommand))]
    private Post selectedPost;

    private readonly Func<Uri, Task> openUri;

    public PostsViewModel(IRedditClient client, Func<Uri, Task> openUri = null)
    {
        this.client = client;
        this.openUri = openUri;
    }

    protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
    {
        var result = await this.client.GetPostsAsync(this.Subreddit, this.SortMode, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        this.PostCollection = result;
    }

    [RelayCommand]
    public async Task Close()
    {
        await this.RequestCloseAsync();
    }

    public bool CanNext => this.PostCollection != null && this.PostCollection.HasNext;
    [RelayCommand(CanExecute = nameof(CanNext))]
    public async Task NextAsync()
    {
        this.PostCollection = await this.PostCollection.NextAsync();
    }

    public bool CanPrev => this.PostCollection != null && this.PostCollection.HasPrev;
    [RelayCommand(CanExecute = nameof(CanPrev))]
    public async Task PrevAsync()
    {
        this.PostCollection = await this.PostCollection.PrevAsync();
    }

    public bool CanOpenSelected => this.SelectedPost != null;
    [RelayCommand(CanExecute = nameof(CanOpenSelected))]
    public async Task OpenSelected()
    {
        if (this.SelectedPost == null)
            return;

        if (Uri.TryCreate(this.SelectedPost.LinkUrl, UriKind.Absolute, out var link) && link.Scheme is "http" or "https")
        {
            if (this.openUri != null) await this.openUri(link);
            else Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true });
        }
    }

    public bool CanOpenSelectedComments => this.SelectedPost != null && this.SelectedPost.NumComments > 0;
    [RelayCommand(CanExecute = nameof(CanOpenSelectedComments))]
    public void OpenSelectedComments()
    {
        if (this.SelectedPost == null)
            return;

        this.PostCommentsOpened?.Invoke(this, new PostCommentsOpenedEventArgs() { PostId36 = this.SelectedPost.Id36 });
    }
}

public class PostCommentsOpenedEventArgs : EventArgs
{
    public string PostId36 { get; set; }
}
