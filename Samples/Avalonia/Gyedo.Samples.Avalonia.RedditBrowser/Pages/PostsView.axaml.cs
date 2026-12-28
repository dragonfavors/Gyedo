using Avalonia.Controls;

namespace Gyedo.Samples.RedditBrowser.Pages;

public partial class PostsView : UserControl
{
    public PostsView() => this.InitializeComponent();

    private void OnDoubleTapped(object sender, global::Avalonia.Input.TappedEventArgs args)
    {
        if (this.DataContext is PostsViewModel model && model.OpenSelectedCommand.CanExecute(null))
            model.OpenSelectedCommand.Execute(null);
    }
}
