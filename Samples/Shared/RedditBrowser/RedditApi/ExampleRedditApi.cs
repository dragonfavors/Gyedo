using Gyedo.Samples.RedditBrowser.RedditApi.Contracts;
using ContractPost = Gyedo.Samples.RedditBrowser.RedditApi.Contracts.Post;

namespace Gyedo.Samples.RedditBrowser.RedditApi;

/// <summary>앱에서 실제 요청과 같은 경로를 통과하는 로컬 예제 응답입니다.</summary>
internal sealed class ExampleRedditApi : IRedditApi
{
    public Task<PostsResponse> FetchPostsAsync(string subreddit, string mode, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new PostsResponse
        {
            Data = new PostsResponseData
            {
                Children =
                [
                    new ContractPost { Data = new PostData
                    {
                        Id = "1", Title = $"[예제] r/{subreddit} · Gyedo Playground ({mode})",
                        Url = "https://github.com/dragonfavors/Gyedo", NumComments = 1
                    }},
                    new ContractPost { Data = new PostData
                    {
                        Id = "2", Title = "[예제] Avalonia 시작하기", Url = "https://docs.avaloniaui.net/"
                    }}
                ]
            }
        });
    }

    public Task<List<CommentsResponse>> FetchCommentsAsync(string subreddit, string postId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new List<CommentsResponse>
        {
            new() { Data = new CommentsResponseData { Children =
            [
                new CommentListing { Kind = "t1", Data = new CommentData { Author = "Gyedo", Body = "로컬 데이터로 불러온 예제 댓글입니다." } }
            ] } }
        });
    }

    public Task<PostsResponse> FetchNextPostsAsync(string subreddit, string mode, string after, int count,
        CancellationToken cancellationToken = default) => this.FetchPostsAsync(subreddit, mode, cancellationToken);

    public Task<PostsResponse> FetchPrevPostsAsync(string subreddit, string mode, string before, int count,
        CancellationToken cancellationToken = default) => this.FetchPostsAsync(subreddit, mode, cancellationToken);
}
