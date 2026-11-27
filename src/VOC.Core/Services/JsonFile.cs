using System.Text.Json;
using System.Text.Json.Serialization;

namespace VOC.Core.Services;

internal static class JsonFile
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Dosyayı okur. Bozuksa null döner ve (backupCorrupt ise) üzerine yazılmadan önce yedeğini alır.</summary>
    public static T? Read<T>(string path, bool backupCorrupt = true) where T : class
    {
        try
        {
            if (!File.Exists(path)) return null;
            using (var fs = File.OpenRead(path))
                return JsonSerializer.Deserialize<T>(fs, Options);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            if (backupCorrupt)
            {
                try { File.Copy(path, $"{path}.bozuk-{DateTime.Now:yyyyMMddHHmmss}", true); }
                catch (IOException) { }
            }
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Atomik yazma: önce geçici dosya, sonra yer değiştirme.</summary>
    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
        File.Move(tmp, path, true);
    }
}
