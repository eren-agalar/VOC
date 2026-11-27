using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Windows;

namespace VOC.Services;

/// <summary>"Tek pencere" ayarı: ikinci açılış, dosya argümanlarını çalışan örneğe iletip kapanır.</summary>
public static class SingleInstance
{
    // string.GetHashCode süreçten sürece değiştiği için kararlı FNV özeti kullanılır.
    private static readonly string Id = "VOC-" + VOC.Core.Services.StableId.Of(Environment.UserName);
    private static Mutex? _mutex;

    /// <summary>Bu süreç birincil örnek olduysa true; değilse argümanları iletir ve false döner.</summary>
    public static bool TryBecomePrimary(string[] args)
    {
        _mutex = new Mutex(true, Id + "-mutex", out var created);
        if (created) return true;
        try
        {
            using var client = new NamedPipeClientStream(".", Id + "-pipe", PipeDirection.Out);
            client.Connect(1500);
            var data = Encoding.UTF8.GetBytes(string.Join("\n", args));
            client.Write(data, 0, data.Length);
        }
        catch (Exception e) when (e is TimeoutException or IOException)
        {
            return true; // birincil örnek yanıt vermiyor: bu süreç normal açılsın
        }
        return false;
    }

    /// <summary>Birincil örnekte gelen argümanları dinler.</summary>
    public static void Listen(Action<string[]> onArgs)
    {
        var t = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    using var server = new NamedPipeServerStream(Id + "-pipe", PipeDirection.In, 1);
                    server.WaitForConnection();
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var text = reader.ReadToEnd();
                    var args = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                    Application.Current?.Dispatcher.BeginInvoke(() => onArgs(args));
                }
                catch (IOException) { Thread.Sleep(200); }
            }
        }) { IsBackground = true, Name = "VOC tek pencere" };
        t.Start();
    }
}
