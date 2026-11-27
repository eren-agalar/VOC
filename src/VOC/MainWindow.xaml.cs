using Wpf.Ui.Controls;

namespace VOC;

public partial class MainWindow : FluentWindow
{
    public MainWindow(IServiceProvider services)
    {
        InitializeComponent();
        RootNavigation.SetServiceProvider(services);
        Loaded += (_, _) => RootNavigation.Navigate(DevSnapshot.Page is { } pg ? Type.GetType($"VOC.Views.{pg}") ?? typeof(Views.PlayerPage) : typeof(Views.PlayerPage));
    }
}
