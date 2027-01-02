using System;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using Gyedo.Samples.Gallery;
using Gyedo.Samples.RedditBrowser.Messages;
using Gyedo.Samples.Playground;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;

namespace Gyedo.Samples.Tests;

[TestFixture, NonParallelizable]
public sealed class PlaygroundTests
{
    private sealed class Visit : IAsyncDisposable
    {
        public int Disposals { get; private set; }
        public ValueTask DisposeAsync()
        {
            this.Disposals++;
            return ValueTask.CompletedTask;
        }
    }

    private static ServiceCollection Configure(Conductor<IScreen>.StackNavigation pages)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton(Mock.Of<IWindowService>());
        services.AddSingleton<OpenPage>(page => pages.ActivateItemAsync(page));
        services.AddPlayground(typeof(PlaygroundTests).Assembly);
        return services;
    }

    [Test]
    public async Task CatalogReturnsToTheSelectedLessonWithoutReinitializingIt()
    {
        var pages = new Conductor<IScreen>.StackNavigation { DisposeChildren = false };
        await using var provider = Configure(pages).BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        var home = provider.GetRequiredService<ShellViewModel>();
        await pages.ActivateAsync();
        try
        {
            await pages.ActivateItemAsync(home);
            var lesson = home.Items.OfType<DialogsViewModel>().Single();
            await home.NavigateCommand.ExecuteAsync(lesson);
            lesson.Memo = "그대로 남을 메모";
            await home.ShowSamplesCommand.ExecuteAsync(null);
            var catalog = (ExampleCatalogViewModel)pages.ActiveItem;
            Assert.That(catalog.Examples.Select(entry => entry.Name), Is.Unique);
            Assert.That(catalog.Examples.Count, Is.EqualTo(10));

            foreach (var example in catalog.Examples)
            {
                await example.OpenCommand.ExecuteAsync(null);
                var page = (ExamplePageViewModel)pages.ActiveItem;
                Assert.That(page.Example, Is.SameAs(example));
                var screen = page.ActiveItem;
                Assert.That(screen.IsActive, Is.True, example.Name);
                Assert.That(await screen.RequestCloseAsync(), Is.True);
                Assert.That(screen.Parent, Is.Null);
                Assert.That(screen.ScreenState, Is.EqualTo(ScreenState.Closed));
                if (screen is RedditBrowser.Pages.ShellViewModel reddit)
                    Assert.That(reddit.AlwaysMessenger.IsRegistered<OpenSubredditRequest>(reddit), Is.False);
                Assert.That(pages.ActiveItem, Is.SameAs(catalog));
            }

            await pages.GoBackAsync();
            Assert.That(pages.ActiveItem, Is.SameAs(home));
            Assert.That(home.ActiveItem, Is.SameAs(lesson));
            Assert.That(lesson.Memo, Is.EqualTo("그대로 남을 메모"));
        }
        finally { await pages.CloseAsync(); }
    }

    [Test]
    public async Task RevisitingAnExampleCreatesANewScopeAndReleasesThePreviousOne()
    {
        var pages = new Conductor<IScreen>.StackNavigation { DisposeChildren = false };
        var services = Configure(pages);
        Visit current = null;
        services.AddScoped<Visit>();
        services.AddScoped(sp =>
        {
            current = sp.GetRequiredService<Visit>();
            return new Hello.ShellViewModel(sp.GetRequiredService<IWindowService>());
        });
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var catalog = provider.GetRequiredService<ExampleCatalogViewModel>();
        var hello = catalog.Examples.Single(example => example.Name == "Hello");
        await pages.ActivateAsync();
        try
        {
            await pages.ActivateItemAsync(catalog);
            await hello.OpenCommand.ExecuteAsync(null);
            var first = current;
            Assert.That(first.Disposals, Is.Zero);
            await pages.GoBackAsync();
            Assert.That(first.Disposals, Is.EqualTo(1));
            await hello.OpenCommand.ExecuteAsync(null);
            Assert.That(current, Is.Not.SameAs(first));
        }
        finally { await pages.CloseAsync(); }
        Assert.That(current.Disposals, Is.EqualTo(1));
    }
}
