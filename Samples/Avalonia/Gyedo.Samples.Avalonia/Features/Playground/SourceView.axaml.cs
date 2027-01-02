using Avalonia.Controls;

namespace Gyedo.Samples.Playground;

public partial class SourceView : UserControl
{
    public SourceView()
    {
        this.InitializeComponent();
        this.SizeChanged += (_, e) =>
        {
            this.Picker.IsVisible = e.NewSize.Width < 600;
            this.Files.IsVisible = !this.Picker.IsVisible;
        };
    }
}
