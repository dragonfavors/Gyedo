using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Gyedo.Samples.Gallery;

public partial class ExampleCatalogView : UserControl
{
    public ExampleCatalogView()
    {
        this.InitializeComponent();
        this.Catalog.SizeChanged += (_, args) =>
        {
            if (this.Catalog.ItemsPanelRoot is UniformGrid grid)
                grid.Columns = args.NewSize.Width >= 760 ? 2 : 1;
        };
    }
}
