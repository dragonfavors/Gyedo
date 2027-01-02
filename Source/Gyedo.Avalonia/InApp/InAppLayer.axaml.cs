using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Gyedo.Avalonia;

internal partial class InAppLayer : UserControl
{
    internal Button Dismiss => this.DismissButton;

    public InAppLayer(Control content, bool dialog, string title)
    {
        this.InitializeComponent();
        this.Heading.Text = string.IsNullOrWhiteSpace(title) ? AutomationProperties.GetName(content) : title;
        this.DismissButton.Content = new PathIcon
        {
            Width = 15, Height = 15,
            Data = StreamGeometry.Parse(dialog
                ? "M1,2 L2,1 8,7 14,1 15,2 9,8 15,14 14,15 8,9 2,15 1,14 7,8 Z"
                : "M0,8 L8,0 9,1 3,7 16,7 16,9 3,9 9,15 8,16 Z")
        };
        AutomationProperties.SetName(this.DismissButton, dialog ? "닫기" : "뒤로");
        if (dialog)
        {
            this.Backdrop.Background = new SolidColorBrush(Color.FromArgb(105, 0, 0, 0));
            this.Backdrop.Padding = new Thickness(16);
            this.Panel.CornerRadius = new CornerRadius(12);
            this.Panel.ClipToBounds = true;
            this.Panel.VerticalAlignment = VerticalAlignment.Center;
            this.Panel.MaxWidth = Math.Min(720, content.MaxWidth);
            this.Body.Content = new ScrollViewer { Content = content };
        }
        else this.Body.Content = content;
    }
}
