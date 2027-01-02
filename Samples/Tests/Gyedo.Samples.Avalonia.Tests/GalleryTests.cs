using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Gyedo.Avalonia;
using Gyedo.Samples.Gallery;
using Gyedo.Samples.Playground;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;

[assembly: AvaloniaTestApplication(typeof(Gyedo.Samples.Tests.GalleryTests))]

namespace Gyedo.Samples.Tests;

[TestFixture, NonParallelizable]
public sealed class GalleryTests
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseHeadless(new());

    private static async Task InspectAsync(int width, Func<Window, IServiceProvider, Task> check)
    {
        var lifetime = new Mock<ISingleViewApplicationLifetime>();
        lifetime.SetupProperty(x => x.MainView);
        var app = new Application { ApplicationLifetime = lifetime.Object };
        var bootstrapper = new GalleryBootstrapper();
        await bootstrapper.StartAsync(app);
        var window = new Window { Width = width, Height = 780, Content = lifetime.Object.MainView };
        try
        {
            window.Show();
            await LayoutAsync();
            await check(window, bootstrapper.Services);
        }
        finally
        {
            window.Close();
            await app.ShutdownGyedoAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    private static Task LayoutAsync() => Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background).GetTask();

    [AvaloniaTest]
    public Task AllExamplesOpenAndReturnToTheSamePlayground() => InspectAsync(390, async (window, services) =>
    {
        var root = services.GetRequiredService<ShellViewModel>();
        var navigation = services.GetRequiredService<IInAppWindowService>();
        Assert.That(root.Items.Count, Is.EqualTo(5));
        var initial = root.ActiveItem;
        await root.ShowSamplesCommand.ExecuteAsync(null);
        await LayoutAsync();
        var catalog = window.GetVisualDescendants().OfType<ExampleCatalogView>().Single();
        var menu = (ExampleCatalogViewModel)catalog.DataContext;
        Assert.That(menu.Examples.Count, Is.EqualTo(10));
        foreach (var example in menu.Examples)
        {
            await example.OpenCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(5));
            await LayoutAsync();
            Assert.That(catalog.IsEffectivelyVisible, Is.False, example.Name);
            var page = window.GetVisualDescendants().OfType<ExamplePageView>().Single();
            var detail = (ExamplePageViewModel)page.DataContext;
            var content = services.GetRequiredService<IViewManager>().GetView(detail.ActiveItem);
            Assert.That(detail.Example, Is.SameAs(example));
            Assert.That(detail.ActiveItem.IsActive, Is.True);
            Assert.That(content.IsEffectivelyVisible, Is.True, example.Name);
            Assert.That(content.GetType().Assembly, Is.SameAs(typeof(App).Assembly));

            var code = example.ShowSourceCommand.ExecuteAsync(null);
            await LayoutAsync();
            var sourceView = window.GetVisualDescendants().OfType<SourceView>().Single();
            var source = (SourceViewModel)sourceView.DataContext;
            Assert.That(source.Files.Any(name => name.EndsWith(".axaml")), Is.True, example.Name);
            Assert.That(source.Files.Any(name => name.EndsWith(".xaml")), Is.False, example.Name);
            foreach (var file in source.Files)
            {
                source.SelectedFile = file;
                Assert.That(source.Source, Is.Not.Empty, file);
            }
            await source.DoneCommand.ExecuteAsync(null);
            await code.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(detail.ActiveItem.IsActive, Is.True);

            if (detail.ActiveItem is CustomStartup.MainVM startup)
                await startup.CloseCommand.ExecuteAsync(null);
            else
                Assert.That(await navigation.GoBackAsync(), Is.True);
            Assert.That(detail.ActiveItem, Is.Null);
            Assert.That(catalog.IsEffectivelyVisible, Is.True, example.Name);
        }

        Assert.That(await navigation.GoBackAsync(), Is.True);
        Assert.That(root.IsActive, Is.True);
        Assert.That(root.ActiveItem, Is.SameAs(initial));
    });

    [AvaloniaTest]
    public Task LessonsExposeTheirSourcesAndUseTheSameDialogWorkflow() => InspectAsync(1130, async (window, services) =>
    {
        var root = services.GetRequiredService<ShellViewModel>();
        var navigation = services.GetRequiredService<IInAppWindowService>();
        foreach (var lesson in root.Items)
        {
            await root.NavigateCommand.ExecuteAsync(lesson);
            await LayoutAsync();
            Assert.That(root.ActiveItem, Is.SameAs(lesson));
            var sources = services.GetRequiredService<SampleSources>().ForLesson(lesson);
            foreach (string file in sources.Files)
            {
                sources.SelectedFile = file;
                Assert.That(sources.Source, Is.Not.Empty, file);
            }
            await sources.CloseAsync();
        }

        var dialogs = root.Items.OfType<DialogsViewModel>().Single();
        await root.NavigateCommand.ExecuteAsync(dialogs);
        foreach (var edit in new[] { dialogs.EditCommand, dialogs.EditInAppCommand })
        {
            var result = edit.ExecuteAsync(null);
            await LayoutAsync();
            Assert.That(window.GetVisualDescendants().OfType<MemoView>().Single().IsEffectivelyVisible, Is.True);
            Assert.That(await navigation.GoBackAsync(), Is.True);
            await result.WaitAsync(TimeSpan.FromSeconds(5));
        }
    });
}
