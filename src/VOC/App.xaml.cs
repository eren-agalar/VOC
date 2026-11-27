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
        var theme = DevSnapshot.ThemeName switch
        {
            "Light" => AppTheme.Light,
            "Dark" => AppTheme.Dark,
            _ => settings.Current.Interface.Theme,
        };
        // Güncelleme ekranı ana pencereden önce açılabileceği için uygulama, pencere kapanınca kendiliğinden kapanmasın.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Theme.Apply(theme);
        _ = StartAsync(e.Args, theme, settings, devRun);
    }

    private bool _mainShown;
    private System.Windows.Threading.DispatcherTimer? _updateTimer;
    private bool _updating;

    /// <summary>Güncellemeler açık mı? Geliştirme çalıştırmalarında ve VOC_NO_UPDATE ile kapalıdır.</summary>
    private static bool UpdatesEnabled(bool devRun)
    {
#if DEBUG
        // Geliştirme derlemesinde yalnız açıkça istenirse (sahte sunucuyla test).
        return Environment.GetEnvironmentVariable("VOC_UPDATE_TEST") == "1";
#else
        return !devRun && Environment.GetEnvironmentVariable("VOC_NO_UPDATE") is not { Length: > 0 };
#endif
    }

    private static UpdateService CreateUpdateService()
    {
        // Büyük kurulum dosyası için ayrı istemci: genel istemcinin zaman aşımı indirmeyi keserdi.
        var http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All })
        {
            Timeout = System.Threading.Timeout.InfiniteTimeSpan,
        };
        var api = "https://api.github.com";
#if DEBUG
        if (Environment.GetEnvironmentVariable("VOC_UPDATE_API") is { Length: > 0 } testApi) api = testApi;
#endif
        return new UpdateService(http, "eren-agalar/VOC", api);
    }

    private static Version CurrentVersion => typeof(App).Assembly.GetName().Version ?? new Version(0, 0, 0);

    /// <summary>Yeni sürüm denetimi; ağ hatasında null (çevrimdışı kullanıma izin verilir).</summary>
    private static async Task<UpdateInfo?> TryCheckAsync(UpdateService svc, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        try { return await svc.CheckAsync(CurrentVersion, cts.Token); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private async Task StartAsync(string[] args, AppTheme theme, SettingsService settings, bool devRun)
    {
        if (UpdatesEnabled(devRun))
        {
            var svc = CreateUpdateService();
            var splash = new Views.UpdateWindow(svc);
            splash.ShowChecking();
            splash.Show();
            var info = await TryCheckAsync(svc, TimeSpan.FromSeconds(6));
            if (info != null)
            {
                _updating = true;
                splash.StartUpdate(info); // zorunlu: ana pencere hiç açılmaz
                return;
            }
            splash.Close();
            StartPeriodicChecks(svc);
        }
        ShowMain(args, theme, settings);
    }

    private void ShowMain(string[] args, AppTheme theme, SettingsService settings)
    {
        var window = Services.GetRequiredService<MainWindow>();
        if (!(DevSnapshot.Enabled || Environment.GetEnvironmentVariable("VOC_TOPMOST") == "1")) SingleInstance.Listen(a =>
        {
            if (_updating) return;
            window.OpenStartupArgs(a);
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
        });
        Theme.Apply(theme, window);
        settings.Changed += () => Theme.Apply(settings.Current.Interface.Theme, window);
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        _mainShown = true;
        if (Environment.GetEnvironmentVariable("VOC_TOPMOST") == "1") window.Topmost = true;
        window.Show();
        window.OpenStartupArgs(args);
        if (DevSnapshot.Enabled) DevSnapshot.Schedule(window);
        else _ = DevSnapshot.RunStepsAsync(window);
    }

    /// <summary>Program açık kaldıkça yeni sürüm yayınlanırsa da güncelleme zorunlu tutulur.</summary>
    private void StartPeriodicChecks(UpdateService svc)
    {
        var interval = TimeSpan.FromHours(3);
#if DEBUG
        if (double.TryParse(Environment.GetEnvironmentVariable("VOC_UPDATE_INTERVAL_SEC"), out var sec)) interval = TimeSpan.FromSeconds(sec);
#endif
        _updateTimer = new System.Windows.Threading.DispatcherTimer { Interval = interval };
        _updateTimer.Tick += async (_, _) =>
        {
            if (_updating) return;
            var info = await TryCheckAsync(svc, TimeSpan.FromSeconds(15));
            if (info == null || _updating) return;
            _updating = true;
            _updateTimer.Stop();
            Services.GetRequiredService<PlayerService>().Stop();
            var main = MainWindow;
            if (main is MainWindow mw && mw.IsFullscreen) mw.SetFullscreen(false);
            if (main != null) main.IsEnabled = false;
            var win = new Views.UpdateWindow(svc) { Owner = main, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            win.Show();
            win.StartUpdate(info);
        };
        _updateTimer.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (Services != null && _mainShown)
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
