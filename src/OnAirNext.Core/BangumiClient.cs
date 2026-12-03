using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace OnAirNext.Core;

public sealed class BangumiClient : IDisposable
{
    private readonly HttpClient http;
    private string? token;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public BangumiClient(HttpMessageHandler? handler = null)
    {
        http = handler is null ? new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) : new HttpClient(handler);
        http.BaseAddress = new Uri("https://api.bgm.tv/");
        http.Timeout = TimeSpan.FromSeconds(25);
        http.MaxResponseContentBufferSize = 16 * 1024 * 1024;
        http.DefaultRequestHeaders.UserAgent.ParseAdd("OnAirNext/0.3.0 (https://github.com/GooPigeon/onair-next)");
    }
    public bool IsConnected => token is not null;
    public void SetToken(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) { token = null; return; }
        if (trimmed.Length > 4096 || trimmed.Any(c => c < 33 || c > 126)) throw new ArgumentException("令牌格式无效。请粘贴完整令牌，不要包含空格、换行或非英文字符。");
        token = trimmed;
    }
    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body, bool auth, CancellationToken ct)
    {
        if (auth && token is null) throw new InvalidOperationException("请先连接 Bangumi 访问令牌。");
        using var request = new HttpRequestMessage(method, path);
        if (auth) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        var response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            var status = response.StatusCode; response.Dispose();
            throw new HttpRequestException(status switch
            {
                HttpStatusCode.Unauthorized => "令牌无效或已过期，请重新连接。",
                HttpStatusCode.Forbidden => "此令牌没有访问权限。",
                HttpStatusCode.NotFound => "Bangumi 上未找到此内容。",
                HttpStatusCode.TooManyRequests => "请求过于频繁，请稍后重试。",
                _ => $"Bangumi 请求失败（{(int)status}），请稍后重试。"
            }, null, status);
        }
        return response;
    }
    private async Task<T> Get<T>(string path, bool auth, CancellationToken ct)
    {
        using var response = await Send(HttpMethod.Get, path, null, auth, ct);
        var value = await response.Content.ReadFromJsonAsync<T>(Json, ct) ?? throw new InvalidDataException("Bangumi 返回空数据。");
        if (value is List<CalendarDay> days && days.Any(d => d is null || d.Weekday is null || d.Items is null || d.Items.Any(s => s is null || s.Id <= 0))) throw new InvalidDataException("放送日历格式无效。");
        if (value is Subject subject && subject.Id <= 0) throw new InvalidDataException("条目格式无效。");
        if (value is Page<Episode> { Data: null } or Page<RemoteCollection> { Data: null } or Page<RemoteEpisode> { Data: null }) throw new InvalidDataException("Bangumi 返回无效分页数据。");
        return value;
    }
    public Task<List<CalendarDay>> Calendar(CancellationToken ct = default) => Get<List<CalendarDay>>("calendar", false, ct);
    public Task<Subject> Subject(int id, CancellationToken ct = default) => Get<Subject>($"v0/subjects/{Positive(id)}", false, ct);
    public async Task<Page<Subject>> Search(string query, int offset = 0, int type = 2, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return new(0, []);
        using var response = await Send(HttpMethod.Post, $"v0/search/subjects?limit=20&offset={Math.Max(0, offset)}", new { keyword = query.Trim(), sort = "match", filter = new { type = new[] { type }, nsfw = false } }, false, ct);
        var page = await response.Content.ReadFromJsonAsync<Page<Subject>>(Json, ct) ?? throw new InvalidDataException("Bangumi 返回空数据。");
        if (page.Data is null || page.Data.Any(s => s is null || s.Id <= 0)) throw new InvalidDataException("搜索结果格式无效。");
        return page;
    }
    public async Task<List<Episode>> Episodes(int id, CancellationToken ct = default)
    {
        var all = new List<Episode>();
        for (int offset = 0; ; offset += 100)
        {
            var page = await Get<Page<Episode>>($"v0/episodes?subject_id={Positive(id)}&limit=100&offset={offset}", false, ct);
            all.AddRange(page.Data);
            if (page.Data.Count == 0 || offset + page.Data.Count >= page.Total) break;
            if (offset >= 9900) throw new InvalidDataException("章节数量超过安全限制。");
        }
        return all.OrderBy(e => e.Type).ThenBy(e => e.Sort).ToList();
    }
    public Task<User> Me(CancellationToken ct = default) => Get<User>("v0/me", true, ct);
    public async Task<List<RemoteCollection>> Collections(string username, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username)) throw new ArgumentException("用户名不能为空。");
        var all = new List<RemoteCollection>();
        for (int offset = 0; ; offset += 100)
        {
            var page = await Get<Page<RemoteCollection>>($"v0/users/{Uri.EscapeDataString(username)}/collections?limit=100&offset={offset}", true, ct);
            all.AddRange(page.Data);
            if (page.Data.Count == 0 || offset + page.Data.Count >= page.Total) break;
            if (offset >= 9900) throw new InvalidDataException("收藏数量超过安全限制。");
        }
        return all;
    }
    public async Task<List<RemoteEpisode>> EpisodeCollection(int id, CancellationToken ct = default)
    {
        var all = new List<RemoteEpisode>();
        for (int offset = 0; ; offset += 100)
        {
            var page = await Get<Page<RemoteEpisode>>($"v0/users/-/collections/{Positive(id)}/episodes?limit=100&offset={offset}", true, ct);
            all.AddRange(page.Data);
            if (page.Data.Count == 0 || offset + page.Data.Count >= page.Total) break;
            if (offset >= 9900) throw new InvalidDataException("章节数量超过安全限制。");
        }
        return all;
    }
    public async Task SaveCollection(LibraryEntry entry, CancellationToken ct = default)
    {
        LibraryStore.Validate(new LibraryData { Entries = [entry] });
        using var response = await Send(HttpMethod.Post, $"v0/users/-/collections/{entry.Subject.Id}", new { type = (int)entry.Status, rate = entry.Rate, comment = entry.Comment, tags = entry.Tags, @private = entry.Private }, true, ct);
    }
    public async Task SaveEpisodes(int subjectId, IEnumerable<int> ids, EpisodeStatus status, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        var validated = ids.Select(Positive).Distinct().ToArray();
        if (validated.Length == 0) return;
        foreach (var batch in validated.Chunk(100))
        {
            using var response = await Send(HttpMethod.Patch, $"v0/users/-/collections/{Positive(subjectId)}/episodes", new { episode_id = batch, type = (int)status }, true, ct);
        }
    }
    private static int Positive(int id) => id > 0 ? id : throw new ArgumentOutOfRangeException(nameof(id));
    public void Dispose() => http.Dispose();
}
