using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VOC.Core.Services;

/// <summary>Sayı, string, bool veya null'u string olarak okur; nesne/dizi gelirse null.</summary>
public sealed class FlexStringConverter : JsonConverter<string?>
{
    public override bool HandleNull => true;

    public override string? Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
    {
        switch (r.TokenType)
        {
            case JsonTokenType.String: return r.GetString();
            case JsonTokenType.Number:
                return r.TryGetInt64(out var l) ? l.ToString(CultureInfo.InvariantCulture)
                    : r.GetDouble().ToString(CultureInfo.InvariantCulture);
            case JsonTokenType.True: return "true";
            case JsonTokenType.False: return "false";
            case JsonTokenType.StartObject:
            case JsonTokenType.StartArray: r.Skip(); return null;
            default: return null;
        }
    }

    public override void Write(Utf8JsonWriter w, string? v, JsonSerializerOptions o)
    {
        if (v is null) w.WriteNullValue(); else w.WriteStringValue(v);
    }
}

/// <summary>Sayı veya sayısal string'i int okur; boş/null/geçersiz → 0.</summary>
public sealed class FlexIntConverter : JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
    {
        switch (r.TokenType)
        {
            case JsonTokenType.Number:
                return r.TryGetInt32(out var i) ? i : (int)r.GetDouble();
            case JsonTokenType.String:
                var s = r.GetString();
                if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) return v;
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? (int)d : 0;
            case JsonTokenType.StartObject:
            case JsonTokenType.StartArray: r.Skip(); return 0;
            default: return 0;
        }
    }

    public override void Write(Utf8JsonWriter w, int v, JsonSerializerOptions o) => w.WriteNumberValue(v);
}

internal static class JsonEl
{
    public static string? Str(this JsonElement e, string name)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var p)) return null;
        return p.ValueKind switch
        {
            JsonValueKind.String => p.GetString(),
            JsonValueKind.Number => p.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }

    public static long? Long(this JsonElement e, string name)
        => long.TryParse(e.Str(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    public static JsonElement Obj(this JsonElement e, string name)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var p) ? p : default;
}
