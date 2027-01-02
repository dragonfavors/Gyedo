using Avalonia;
using Avalonia.Controls;

namespace Gyedo.Samples.Playground;

public partial class ShellView : UserControl
{
    public ShellView()
    {
        this.InitializeComponent();
        this.SizeChanged += (_, args) => this.ArrangePanels(args.NewSize);
    }

    private void ArrangePanels(Size size)
    {
        this.Classes.Set("compact", size.Width < 600);
        bool narrow = size.Width < 1040;
        this.Header.Margin = narrow ? new Thickness(12, 8) : new Thickness(22, 12);
        Grid.SetRow(this.Tabs, narrow ? 1 : 0);
        Grid.SetColumn(this.Tabs, narrow ? 0 : 1);
        Grid.SetColumnSpan(this.Tabs, narrow ? 3 : 1);
        this.Tabs.Margin = narrow ? new Thickness(0, 8, 0, 0) : default;
        bool stack = size.Width < 840;
        this.Workspace.Margin = stack ? new Thickness(12) : new Thickness(28, 22);
        this.Workspace.ColumnDefinitions = new ColumnDefinitions(stack ? "*" : "2.05*,24,*");
        Grid.SetRow(this.History, stack ? 1 : 0);
        Grid.SetColumn(this.History, stack ? 0 : 2);
        this.History.Height = stack ? Math.Clamp(size.Height * 0.22, 96, 210) : double.NaN;
        this.History.Margin = stack ? new Thickness(0, 12, 0, 0) : default;
        this.Latest.IsVisible = size.Width >= 430 && (stack || size.Width >= 1080);
    }
}
