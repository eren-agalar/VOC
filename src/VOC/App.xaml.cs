using System.Net.Http;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using VOC.Core.Models;
using VOC.Core.Services;
using VOC.Services;

namespace VOC;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        LibVLCSharp.Shared.Core.Initialize();
        // Beklenmeyen hata uygulamayı kapatmasın: günlüğe yaz, kullanıcıya bildir.
        DispatcherUnhandledException += (_, ex) =>
        {
            try
            {
                System.IO.Directory.CreateDirectory(AppPaths.Logs);
                System.IO.File.AppendAllText(System.IO.Path.Combine(AppPaths.Logs, "hatalar.log"), DateTime.Now.ToString("u") + " " + ex.Exception + Environment.NewLine);
            }
            catch (System.IO.IOException) { }
            System.Windows.MessageBox.Show("Beklenmeyen bir hata oluştu: " + ex.Exception.Message, "VOC", MessageBoxButton.OK, MessageBoxImage.Warning);
            ex.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (_, ex) => ex.SetObserved();
        if (Environment.GetEnvironmentVariable("VOC_BINDING_TRACE") is { Length: > 0 } trace)
        {
            System.Diagnostics.PresentationTraceSources.DataBindingSource.Listeners.Add(new System.Diagnostics.TextWriterTraceListener(trace));
            System.Diagnostics.PresentationTraceSources.DataBindingSource.Switch.Level = System.Diagnostics.SourceLevels.Warning;
            System.Diagnostics.Trace.AutoFlush = true;
        }
        var sc = new ServiceCollection();
        ConfigureServices(sc);
        Services = sc.BuildServiceProvider();

        var settings = Services.GetRequiredService<SettingsService>();
        var devRun = DevSnapshot.Enabled || Environment.GetEnvironmentVariable("VOC_TOPMOST") == "1";
        if (settings.Current.Interface.SingleInstance && !devRun && !SingleInstance.TryBecomePrimary(e.Args))
        {
            Shutdown();
            return;
        }
        var window = Services.GetRequiredService<MainWindow>();
        if (!devRun) SingleInstance.Listen(args =>
        {
            window.OpenStartupArgs(args);
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
        });
        var theme = DevSnapshot.ThemeName switch
        {
            "Light" => AppTheme.Light,
            "Dark" => AppTheme.Dark,
            _ => settings.Current.Interface.Theme,
        };
        Theme.Apply(theme, window);
        settings.Changed += () => Theme.Apply(settings.Current.Interface.Theme, window);
        MainWindow = window;
        if (Environment.GetEnvironmentVariable("VOC_TOPMOST") == "1") window.Topmost = true;
        window.Show();
        window.OpenStartupArgs(e.Args);
        if (DevSnapshot.Enabled) DevSnapshot.Schedule(window);
        else _ = DevSnapshot.RunStepsAsync(window);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (Services != null && MainWindow != null)
        {
            Services.GetRequiredService<PlayerService>().Dispose();
            Services.GetRequiredService<LibraryStore>().Save();
        }
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection sc)
    {
        var root = AppPaths.Root;
        sc.AddSingleton(new SettingsService(root));
        sc.AddSingleton(new ProfileStore(root));
        sc.AddSingleton(new LibraryStore(root));
        sc.AddSingleton(sp =>
        {
            var s = sp.GetRequiredService<SettingsService>().Current.Network;
            var http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All })
            {
                Timeout = TimeSpan.FromSeconds(Math.Max(5, s.TimeoutSeconds)),
            };
            http.DefaultRequestHeaders.UserAgent.ParseAdd(string.IsNullOrWhiteSpace(s.UserAgent) ? "VOC/1.0" : s.UserAgent);
            return http;
        });
        sc.AddSingleton(sp => new CatalogService(sp.GetRequiredService<HttpClient>(), AppPaths.Cache, sp.GetRequiredService<SettingsService>()));
        sc.AddSingleton<EpgService>();
        sc.AddSingleton<AppState>();
        sc.AddSingleton<PlayerService>();
        sc.AddSingleton<MainWindow>();
        foreach (var t in typeof(App).Assembly.GetTypes())
        {
            if (t.Namespace == "VOC.Views" && t.IsSubclassOf(typeof(System.Windows.Controls.Page)))
                sc.AddSingleton(t);
            else if (t.Namespace == "VOC.ViewModels" && t.IsClass && !t.IsAbstract && t.Name.EndsWith("ViewModel"))
                sc.AddSingleton(t);
        }
    }
}
