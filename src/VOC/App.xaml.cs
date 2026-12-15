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
        var settings = new SettingsService(AppPaths.Root);
        var devRun = DevSnapshot.Enabled || Environment.GetEnvironmentVariable("VOC_TOPMOST") == "1";
        if (settings.Current.Interface.SingleInstance && !devRun && !SingleInstance.TryBecomePrimary(e.Args))
        {
            Shutdown();
            return;
        }
        // İkinci süreç yalnız dosya adını iletir. Motoru ve profilleri baştan yüklemez.
        LibVLCSharp.Shared.Core.Initialize();
        var sc = new ServiceCollection();
        ConfigureServices(sc, settings);
        Services = sc.BuildServiceProvider();
        var theme = DevSnapshot.ThemeName switch
        {
            "Light" => AppTheme.Light,
            "Dark" => AppTheme.Dark,
            _ => settings.Current.Interface.Theme,
        };
        ShowMain(e.Args, theme, settings, devRun);
        if (UpdatesEnabled(devRun)) _ = CheckForUpdatesAsync(_closing.Token);
    }

    private bool _mainShown;
    private readonly CancellationTokenSource _closing = new();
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
    private static async Task<UpdateInfo?> TryCheckAsync(UpdateService svc, TimeSpan timeout, CancellationToken closing)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(closing);
        cts.CancelAfter(timeout);
        try { return await svc.CheckAsync(CurrentVersion, cts.Token).ConfigureAwait(false); }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException
                                   or InvalidOperationException or OverflowException or System.IO.IOException)
        {
            return null;
        }
    }

    private void ShowMain(string[] args, AppTheme theme, SettingsService settings, bool devRun)
    {
        var window = Services.GetRequiredService<MainWindow>();
        if (settings.Current.Interface.SingleInstance && !devRun) SingleInstance.Listen(a =>
        {
            if (_updating || _closing.IsCancellationRequested) return;
            window.OpenStartupArgs(a);
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
        });
        Theme.Apply(theme, window);
        settings.Changed += () => Theme.Apply(settings.Current.Interface.Theme, window);
        MainWindow = window;
        window.Closed += (_, _) => _closing.Cancel();
        _mainShown = true;
        if (Environment.GetEnvironmentVariable("VOC_TOPMOST") == "1") window.Topmost = true;
        window.StartupArgs = args;
        window.Show();
        if (DevSnapshot.Enabled) DevSnapshot.Schedule(window);
        else _ = DevSnapshot.RunStepsAsync(window);
    }

    /// <summary>Denetimler çakışmaz. Sadece yeni sürüm bulunduğunda arayüze müdahale edilir.</summary>
    private async Task CheckForUpdatesAsync(CancellationToken closing)
    {
        var interval = TimeSpan.FromHours(3);
#if DEBUG
        if (double.TryParse(Environment.GetEnvironmentVariable("VOC_UPDATE_INTERVAL_SEC"), out var sec) && sec > 0)
            interval = TimeSpan.FromSeconds(sec);
#endif
        try
        {
            var svc = await Task.Run(CreateUpdateService, closing);
            var timeout = TimeSpan.FromSeconds(6);
            while (!closing.IsCancellationRequested)
            {
                var info = await Task.Run(() => TryCheckAsync(svc, timeout, closing), closing);
                if (closing.IsCancellationRequested || Dispatcher.HasShutdownStarted) return;
                if (info != null)
                {
                    if (MainWindow is not MainWindow main || !main.IsLoaded) return;
                    _updating = true;
                    Services.GetRequiredService<PlayerService>().Stop();
                    if (main.IsFullscreen) main.SetFullscreen(false);
                    main.IsEnabled = false;
                    var win = new Views.UpdateWindow(svc) { Owner = main, WindowStartupLocation = WindowStartupLocation.CenterOwner };
                    win.Show();
                    win.StartUpdate(info);
                    return;
                }
                await Task.Delay(interval, closing);
                timeout = TimeSpan.FromSeconds(15);
            }
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested) { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _closing.Cancel();
        if (Services != null && _mainShown)
        {
            Services.GetRequiredService<PlayerService>().Dispose();
            Services.GetRequiredService<LibraryStore>().Save();
        }
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection sc, SettingsService settings)
    {
        var root = AppPaths.Root;
        sc.AddSingleton(settings);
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
