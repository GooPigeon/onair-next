using System.Diagnostics;
using System.IO;
using System.Text.Json;
using OnAirNext.Core;

namespace OnAirNext.App;

public sealed class AppContext : IDisposable
{
    public string Folder { get; }
    public LibraryStore Store { get; }
    public LibraryData Data { get; }
    public BangumiClient Api { get; }
    public List<CalendarDay> Calendar { get; set; } = [];
    public string Username { get; set; } = "";
    public bool OfflineTest { get; }
    public string Theme { get; set; } = "system";
    public string? StartupNotice { get; }
    public string CachePath => Path.Combine(Folder, "calendar.json");
    public AppContext(string? folder = null, BangumiClient? api = null, bool offlineTest = false)
    {
        Folder = folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OnAirNext");
        Directory.CreateDirectory(Folder);
        Store = new LibraryStore(Path.Combine(Folder, "library.json"));
        Data = Store.Load();
        Api = api ?? new BangumiClient();
        OfflineTest = offlineTest;
        StartupNotice = Store.RecoveryMessage;
        if (!offlineTest)
        {
            try { Api.SetToken(TokenVault.Read(Path.Combine(Folder, "account.bin"))); }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidDataException or ArgumentException)
            { StartupNotice = "已保存的令牌无法读取，请在设置中重新连接。"; }
        }
        if (File.Exists(CachePath))
        {
            try { Calendar = JsonSerializer.Deserialize<List<CalendarDay>>(File.ReadAllText(CachePath), LibraryStore.Json) ?? []; }
            catch (JsonException) { StartupNotice = "放送缓存损坏，请刷新重新获取。"; }
        }
        var settings = Path.Combine(Folder, "preferences.json");
        if (File.Exists(settings))
        {
            try { Theme = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(settings))?.GetValueOrDefault("theme") ?? "system"; }
            catch (JsonException) { StartupNotice = "外观设置损坏，已使用系统主题。"; }
        }
    }
    public void SavePreferences()
    {
        var path = Path.Combine(Folder, "preferences.json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(new { theme = Theme }));
        File.Move(path + ".tmp", path, true);
    }
    public void Save() => Store.Save(Data);
    public void SaveCalendar()
    {
        var temp = CachePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(Calendar, LibraryStore.Json));
        File.Move(temp, CachePath, true);
    }
    public static void OpenLink(string link)
    {
        var uri = Safety.HttpsLink(link);
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }
    public void Dispose() => Api.Dispose();
}
