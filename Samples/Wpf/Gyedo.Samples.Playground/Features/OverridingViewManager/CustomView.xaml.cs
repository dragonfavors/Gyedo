using System.Windows.Controls;

namespace Gyedo.Samples.OverridingViewManager;

[ViewModel(typeof(ShellViewModel))]
public partial class CustomView : UserControl
{
    public CustomView() => this.InitializeComponent();
}
