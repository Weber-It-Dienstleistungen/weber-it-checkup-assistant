using System.Windows;
using WeberIT.Checkup.App.ViewModels;

namespace WeberIT.Checkup.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();

        var version = typeof(MainWindow).Assembly.GetName().Version;
        VersionLabel.Text = version is null ? "Version unbekannt" : $"v{version.ToString(3)}";
        DataContext = viewModel;
    }
}