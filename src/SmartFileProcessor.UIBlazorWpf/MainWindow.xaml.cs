using System.Windows;

namespace Shield.SmartFileProcessor.UIBlazorWpf;
/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        Startup.Init();
        Resources.Add("services", Startup.Services);
        InitializeComponent();
    }
}
