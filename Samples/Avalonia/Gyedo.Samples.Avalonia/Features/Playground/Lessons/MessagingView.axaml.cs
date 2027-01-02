using Avalonia.Controls;

namespace Gyedo.Samples.Playground;

public partial class MessagingView : UserControl
{
    public MessagingView()
    {
        this.InitializeComponent();
        this.SizeChanged += (_, e) => this.SendButtons.Columns = e.NewSize.Width < 480 ? 1 : 3;
    }
}
