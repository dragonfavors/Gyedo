using System.Windows;

namespace Gyedo.Samples.CustomStartup;

/// <summary>--custom-startup 실행 시 같은 예제 화면을 독립 창에 담습니다.</summary>
public sealed class MainWindow : Window
{
    public MainWindow()
    {
        this.Width = 500;
        this.Height = 220;
        var page = new MainView();
        page.InitializeComponent();
        this.Content = page;
    }
}
