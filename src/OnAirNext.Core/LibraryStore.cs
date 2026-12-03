using System.Text.Json;

namespace OnAirNext.Core;

public sealed class LibraryStore(string path)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public string Path { get; } = System.IO.Path.GetFullPath(path);
    public string? RecoveryMessage { get; private set; }
    public LibraryData Load()
    {
        if (!File.Exists(Path)) return new();
        try { return Parse(File.ReadAllText(Path)); }
        catch (Exception e) when (e is JsonException or InvalidDataException)
        {
            // Preserve the corrupt original for recovery; never silently overwrite it.
            var recovery = Path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
            File.Copy(Path, recovery, false);
            if (File.Exists(Path + ".bak"))
            {
                var backup = Parse(File.ReadAllText(Path + ".bak"));
                RecoveryMessage = "主记录损坏，已恢复上次备份。损坏文件已保留。";
                return backup;
            }
            RecoveryMessage = "本地记录损坏，已保留原文件。可从导出的备份恢复。";
            return new();
        }
    }
    public static LibraryData Parse(string text)
    {
        var data = JsonSerializer.Deserialize<LibraryData>(text, Json) ?? throw new InvalidDataException("备份内容为空。");
        Validate(data);
        return data;
    }
    public static void Validate(LibraryData data)
    {
        if (data.SchemaVersion != 1) throw new InvalidDataException("不支持此备份版本。");
        if (data.Entries is null || data.Entries.Count > 10000) throw new InvalidDataException("收藏数量无效。");
        var ids = new HashSet<int>();
        foreach (var e in data.Entries)
        {
            if (e is null || e.Subject is null || e.Subject.Id <= 0 || !ids.Add(e.Subject.Id) || !Enum.IsDefined(e.Status) || e.Rate is < 0 or > 10 || e.Comment is null || e.Comment.Length > 20000 || e.Tags is null || e.Tags.Any(t => t is null) || e.Episodes is null || e.Episodes.Any(p => p.Key <= 0 || !Enum.IsDefined(p.Value)) || e.EpisodeCache is null || e.EpisodeCache.Any(p => p is null || p.Id <= 0) || e.PendingEpisodes is null || e.PendingEpisodes.Any(id => !e.Episodes.ContainsKey(id)))
                throw new InvalidDataException("收藏记录格式无效。");
            if (e.Subject.Name is null || e.Subject.NameCn is null || e.Subject.Summary is null || e.Subject.Date is null || e.Subject.AirDate is null) throw new InvalidDataException("条目字段无效。");
        }
    }
    public void Save(LibraryData data)
    {
        Validate(data);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temp = Path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, data, Json);
            stream.Flush(true);
        }
        if (File.Exists(Path)) File.Replace(temp, Path, Path + ".bak", true);
        else File.Move(temp, Path);
    }
    public void Merge(LibraryData target, LibraryData imported)
    {
        Validate(imported);
        foreach (var entry in imported.Entries)
        {
            var old = target.Entries.Find(e => e.Subject.Id == entry.Subject.Id);
            if (old is not null && old.UpdatedAt >= entry.UpdatedAt) continue;
            if (old is not null) target.Entries.Remove(old);
            // Imported state is local until the user explicitly sends it.
            entry.Dirty = true;
            entry.PendingEpisodes = entry.Episodes.Keys.ToHashSet();
            target.Entries.Add(entry);
        }
    }
}
