using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Gyedo.Avalonia;

internal sealed class InAppPrompt : Screen
{
    private readonly string message;
    private readonly string accept;
    private readonly string cancel;

    public InAppPrompt(string message, string title, string accept, string cancel)
    {
        this.DisplayName = title;
        this.message = message;
        this.accept = accept;
        this.cancel = cancel;
    }

    public Control CreateContent()
    {
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var yes = new Button { Content = this.accept, IsDefault = this.cancel == null };
        yes.Click += async (_, _) => await this.RequestCloseAsync(true);
        buttons.Children.Add(yes);
        if (this.cancel != null)
        {
            var no = new Button { Content = this.cancel, IsDefault = true };
            no.Click += async (_, _) => await this.RequestCloseAsync(false);
            buttons.Children.Add(no);
        }

        return new StackPanel
        {
            Spacing = 20, Margin = new Thickness(20), MaxWidth = 420,
            Children =
            {
                new TextBlock { Text = this.message, TextWrapping = TextWrapping.Wrap },
                buttons
            }
        };
    }
}
