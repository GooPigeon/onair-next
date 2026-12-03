using System.Text.Json.Serialization;

namespace OnAirNext.Core;

public record Subject
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    [JsonPropertyName("name_cn")] public string NameCn { get; init; } = "";
    public string Summary { get; init; } = "";
    public int Eps { get; init; }
    [JsonPropertyName("total_episodes")] public int TotalEpisodes { get; init; }
    public int Type { get; init; } = 2;
    public string Date { get; init; } = "";
    [JsonPropertyName("air_date")] public string AirDate { get; init; } = "";
    public Rating? Rating { get; init; }
    [JsonIgnore] public string Title => string.IsNullOrWhiteSpace(NameCn) ? Name : NameCn;
    [JsonIgnore] public string Subtitle => Name == Title ? $"Bangumi #{Id}" : Name;
    [JsonIgnore] public string Meta => $"{(Date.Length > 0 ? Date : AirDate)}   ·   {(Eps > 0 ? $"{Eps} 话" : "话数待定")}   ·   {(Rating?.Score > 0 ? $"★ {Rating.Score:0.0}" : "暂无评分")}";
}
public record Rating(double Score);
public record Weekday(int Id, string Cn);
public record CalendarDay(Weekday Weekday, List<Subject> Items);
public record Episode
{
    public int Id { get; init; }
    public decimal Sort { get; init; }
    public int Type { get; init; }
    public string Name { get; init; } = "";
    [JsonPropertyName("name_cn")] public string NameCn { get; init; } = "";
    public string Airdate { get; init; } = "";
    [JsonIgnore] public string Title => $"{(Type switch { 0 => "EP", 1 => "SP", 2 => "OP", 3 => "ED", 4 => "PV", 5 => "MAD", _ => "其他" })} {Sort:0.##}   {(string.IsNullOrWhiteSpace(NameCn) ? Name : NameCn)}";
}
public record Page<T>(int Total, List<T> Data);
public record User(string Username, string Nickname);
public record RemoteCollection
{
    public Subject Subject { get; init; } = new();
    public int Type { get; init; }
    public int Rate { get; init; }
    public string Comment { get; init; } = "";
    public List<string> Tags { get; init; } = [];
    public bool Private { get; init; }
    [JsonPropertyName("ep_status")] public int EpStatus { get; init; }
}
public record RemoteEpisode(Episode Episode, int Type);
public enum CollectionStatus { Wish = 1, Done = 2, Watching = 3, Paused = 4, Dropped = 5 }
public enum EpisodeStatus { None = 0, Queued = 1, Watched = 2, Dropped = 3 }
public sealed class LibraryEntry
{
    public Subject Subject { get; set; } = new();
    public CollectionStatus Status { get; set; } = CollectionStatus.Watching;
    public int Rate { get; set; }
    public string Comment { get; set; } = "";
    public List<string> Tags { get; set; } = [];
    public bool Private { get; set; }
    public Dictionary<int, EpisodeStatus> Episodes { get; set; } = [];
    public List<Episode> EpisodeCache { get; set; } = [];
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastSyncedAt { get; set; }
    public bool Dirty { get; set; } = true;
    public HashSet<int> PendingEpisodes { get; set; } = [];
    public int? RemoteWatchedCount { get; set; }
    [JsonIgnore] public string StatusText => StatusNames.Collection(Status);
    [JsonIgnore] public int LocalWatchedCount => EpisodeCache.Count > 0 ? EpisodeCache.Count(e => e.Type == 0 && Episodes.GetValueOrDefault(e.Id) == EpisodeStatus.Watched) : Episodes.Values.Count(s => s == EpisodeStatus.Watched);
    [JsonIgnore] public string ProgressText => $"本地 {LocalWatchedCount} / {(Subject.Eps > 0 ? Subject.Eps.ToString() : "?")} 话{(RemoteWatchedCount.HasValue ? $" · 云端 {RemoteWatchedCount}" : "")}";
}
public static class StatusNames
{
    public static string Collection(CollectionStatus s) => s switch { CollectionStatus.Wish => "想看", CollectionStatus.Done => "看过", CollectionStatus.Watching => "在看", CollectionStatus.Paused => "搁置", CollectionStatus.Dropped => "抛弃", _ => "未知" };
    public static string Episode(EpisodeStatus s) => s switch { EpisodeStatus.Queued => "想看", EpisodeStatus.Watched => "看过", EpisodeStatus.Dropped => "抛弃", _ => "未标记" };
}
public sealed class LibraryData
{
    public int SchemaVersion { get; set; } = 1;
    public List<LibraryEntry> Entries { get; set; } = [];
}
