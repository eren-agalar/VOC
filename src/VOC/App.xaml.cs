using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using VOC.Core.Models;

namespace VOC;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var sc = new ServiceCollection();
        ConfigureServices(sc);
        Services = sc.BuildServiceProvider();

        var window = new MainWindow(Services);
        var theme = DevSnapshot.ThemeName == "Light" ? AppTheme.Light : AppTheme.Dark;
        Theme.Apply(theme, window);
        MainWindow = window;
        window.Show();
        if (DevSnapshot.Enabled) DevSnapshot.Schedule(window);
    }

    private static void ConfigureServices(IServiceCollection sc)
    {
        foreach (var t in typeof(App).Assembly.GetTypes())
            if (t.Namespace == "VOC.Views" && t.IsSubclassOf(typeof(System.Windows.Controls.Page)))
                sc.AddTransient(t);
    }
}
