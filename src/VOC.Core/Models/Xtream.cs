using System.Text.Json.Serialization;
using VOC.Core.Services;

namespace VOC.Core.Models;

public sealed class XtreamCategory
{
    [JsonPropertyName("category_id"), JsonConverter(typeof(FlexStringConverter))] public string Id { get; set; } = "";
    [JsonPropertyName("category_name"), JsonConverter(typeof(FlexStringConverter))] public string Name { get; set; } = "";
}

public sealed class XtreamLiveStream
{
    [JsonPropertyName("stream_id"), JsonConverter(typeof(FlexIntConverter))] public int StreamId { get; set; }
    [JsonPropertyName("name"), JsonConverter(typeof(FlexStringConverter))] public string Name { get; set; } = "";
    [JsonPropertyName("stream_icon"), JsonConverter(typeof(FlexStringConverter))] public string? StreamIcon { get; set; }
    [JsonPropertyName("epg_channel_id"), JsonConverter(typeof(FlexStringConverter))] public string? EpgChannelId { get; set; }
    [JsonPropertyName("category_id"), JsonConverter(typeof(FlexStringConverter))] public string? CategoryId { get; set; }
}

public sealed class XtreamVodStream
{
    [JsonPropertyName("stream_id"), JsonConverter(typeof(FlexIntConverter))] public int StreamId { get; set; }
    [JsonPropertyName("name"), JsonConverter(typeof(FlexStringConverter))] public string Name { get; set; } = "";
    [JsonPropertyName("stream_icon"), JsonConverter(typeof(FlexStringConverter))] public string? StreamIcon { get; set; }
    [JsonPropertyName("category_id"), JsonConverter(typeof(FlexStringConverter))] public string? CategoryId { get; set; }
    [JsonPropertyName("container_extension"), JsonConverter(typeof(FlexStringConverter))] public string? ContainerExtension { get; set; }
    [JsonPropertyName("rating"), JsonConverter(typeof(FlexStringConverter))] public string? Rating { get; set; }
}

public sealed class XtreamSeries
{
    [JsonPropertyName("series_id"), JsonConverter(typeof(FlexIntConverter))] public int SeriesId { get; set; }
    [JsonPropertyName("name"), JsonConverter(typeof(FlexStringConverter))] public string Name { get; set; } = "";
    [JsonPropertyName("cover"), JsonConverter(typeof(FlexStringConverter))] public string? Cover { get; set; }
    [JsonPropertyName("plot"), JsonConverter(typeof(FlexStringConverter))] public string? Plot { get; set; }
    [JsonPropertyName("releaseDate"), JsonConverter(typeof(FlexStringConverter))] public string? ReleaseDate { get; set; }
    [JsonPropertyName("rating"), JsonConverter(typeof(FlexStringConverter))] public string? Rating { get; set; }
    [JsonPropertyName("category_id"), JsonConverter(typeof(FlexStringConverter))] public string? CategoryId { get; set; }
}

public sealed class XtreamEpisode
{
    [JsonPropertyName("id"), JsonConverter(typeof(FlexStringConverter))] public string Id { get; set; } = "";
    [JsonPropertyName("episode_num"), JsonConverter(typeof(FlexIntConverter))] public int EpisodeNum { get; set; }
    [JsonPropertyName("title"), JsonConverter(typeof(FlexStringConverter))] public string Title { get; set; } = "";
    [JsonPropertyName("container_extension"), JsonConverter(typeof(FlexStringConverter))] public string? ContainerExtension { get; set; }
    [JsonPropertyName("season"), JsonConverter(typeof(FlexIntConverter))] public int Season { get; set; }
}

public sealed class XtreamSeriesInfo
{
    public string Name { get; set; } = "";
    public string? Cover { get; set; }
    public string? Plot { get; set; }
    public string? Genre { get; set; }
    public string? ReleaseDate { get; set; }
    public string? Rating { get; set; }
    public Dictionary<int, List<XtreamEpisode>> Seasons { get; set; } = new();
}

public sealed class XtreamVodInfo
{
    public string? Plot { get; set; }
    public string? Genre { get; set; }
    public string? ReleaseDate { get; set; }
    public string? Rating { get; set; }
    public string? Image { get; set; }
    public string? Duration { get; set; }
    public string? Director { get; set; }
    public string? Cast { get; set; }
}

public sealed class XtreamAccountInfo
{
    public string Status { get; set; } = "";
    public DateTimeOffset? ExpiresAt { get; set; }
    public int MaxConnections { get; set; }
    public int ActiveConnections { get; set; }
    public bool IsTrial { get; set; }
}

public sealed class XtreamAuthException(string message) : Exception(message);
