using System.Net;
using System.Text;
using System.Text.Json;
using OnAirNext.Core;

var passed = 0;
var failed = 0;
async Task Test(string name, Func<Task> action)
{
    try { await action(); passed++; Console.WriteLine($"PASS {name}"); }
    catch (Exception e) { failed++; Console.WriteLine($"FAIL {name}: {e}"); }
}
void Check(bool condition, string message = "assertion failed") { if (!condition) throw new Exception(message); }
void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new Exception($"expected {typeof(T).Name}"); }
async Task ThrowsAsync<T>(Func<Task> action) where T : Exception { try { await action(); } catch (T) { return; } throw new Exception($"expected {typeof(T).Name}"); }
var folder = Path.Combine(Path.GetTempPath(), "OnAirNextTests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(folder);
LibraryEntry Entry(int id = 12) => new() { Subject = new Subject { Id = id, Name = "Test", NameCn = "测试条目", Eps = 3 } };
await Test("Chinese title and original fallback", () => { Check(Entry().Subject.Title == "测试条目"); Check(new Subject { Name = "Original" }.Title == "Original"); return Task.CompletedTask; });
await Test("Collection status mapping", () => { Check(StatusNames.Collection(CollectionStatus.Watching) == "在看"); Check(StatusNames.Episode(EpisodeStatus.Watched) == "看过"); return Task.CompletedTask; });
await Test("Atomic save / reload / backup", () => { var store = new LibraryStore(Path.Combine(folder, "a.json")); var data = new LibraryData { Entries = [Entry()] }; store.Save(data); data.Entries[0].Rate = 8; store.Save(data); Check(store.Load().Entries[0].Rate == 8); Check(File.Exists(store.Path + ".bak")); Check(!File.Exists(store.Path + ".tmp")); return Task.CompletedTask; });
await Test("Corrupt primary recovers backup and preserves evidence", () => { var store = new LibraryStore(Path.Combine(folder, "a.json")); File.WriteAllText(store.Path, "broken"); Check(store.Load().Entries[0].Rate == 0); Check(store.RecoveryMessage is not null); Check(Directory.GetFiles(folder, "a.json.corrupt-*").Length == 1); return Task.CompletedTask; });
await Test("Corrupt primary without backup preserved", () => { var store = new LibraryStore(Path.Combine(folder, "bad.json")); File.WriteAllText(store.Path, "null"); Check(store.Load().Entries.Count == 0); Check(store.RecoveryMessage is not null); return Task.CompletedTask; });
await Test("Unsupported schema rejected", () => { Throws<InvalidDataException>(() => LibraryStore.Parse("{\"schemaVersion\":2,\"entries\":[]}")); return Task.CompletedTask; });
await Test("Duplicate IDs rejected", () => { Throws<InvalidDataException>(() => LibraryStore.Validate(new LibraryData { Entries = [Entry(), Entry()] })); return Task.CompletedTask; });
await Test("Out of range rating rejected", () => { var e = Entry(); e.Rate = 11; Throws<InvalidDataException>(() => LibraryStore.Validate(new LibraryData { Entries = [e] })); return Task.CompletedTask; });
await Test("Null collections rejected", () => { Throws<InvalidDataException>(() => LibraryStore.Parse("{\"schemaVersion\":1,\"entries\":null}")); return Task.CompletedTask; });
await Test("Null title rejected", () => { Throws<InvalidDataException>(() => LibraryStore.Parse("{\"entries\":[{\"subject\":{\"id\":1,\"name\":null}}]}")); return Task.CompletedTask; });
await Test("Invalid episode enum rejected", () => { var e = Entry(); e.Episodes[1] = (EpisodeStatus)99; Throws<InvalidDataException>(() => LibraryStore.Validate(new LibraryData { Entries = [e] })); return Task.CompletedTask; });
await Test("Import retains newer local edits", () => { var local = Entry(); local.UpdatedAt = DateTimeOffset.UtcNow; var older = Entry(); older.UpdatedAt = local.UpdatedAt.AddDays(-1); var data = new LibraryData { Entries = [local] }; new LibraryStore(Path.Combine(folder, "merge.json")).Merge(data, new LibraryData { Entries = [older] }); Check(ReferenceEquals(data.Entries[0], local)); return Task.CompletedTask; });
await Test("Newer import stages episode changes locally", () => { var incoming = Entry(); incoming.Episodes[3] = EpisodeStatus.Watched; var data = new LibraryData(); new LibraryStore(Path.Combine(folder, "merge.json")).Merge(data, new LibraryData { Entries = [incoming] }); Check(data.Entries[0].Dirty && data.Entries[0].PendingEpisodes.Contains(3)); return Task.CompletedTask; });
await Test("Mark through respects episode kind and fractional sort", () => { var e = Entry(); var eps = new List<Episode> { new() { Id = 1, Sort = 1 }, new() { Id = 2, Sort = 1.5m }, new() { Id = 3, Sort = 2 }, new() { Id = 4, Sort = 1, Type = 1 } }; Safety.MarkThrough(e, eps, eps[1]); Check(e.Episodes.Count == 2 && !e.Episodes.ContainsKey(3) && !e.Episodes.ContainsKey(4)); return Task.CompletedTask; });
await Test("HTTPS URL accepted", () => { Check(Safety.HttpsLink("https://bgm.tv/subject/12").Host == "bgm.tv"); return Task.CompletedTask; });
foreach (var url in new[] { "http://bgm.tv", "javascript:alert(1)", "file:///c:/secret", "https://u:p@localhost/", "not a url" })
    await Test("Unsafe URI rejected: " + url.Split(':')[0], () => { Throws<ArgumentException>(() => Safety.HttpsLink(url)); return Task.CompletedTask; });
await Test("Remote pull protects dirty local entry", () => { var e = Entry(); var data = new LibraryData { Entries = [e] }; var count = SyncService.MergeRemote(data, [new RemoteCollection { Subject = e.Subject, Type = 2 }]); Check(count == 0 && e.Status == CollectionStatus.Watching); return Task.CompletedTask; });
await Test("Remote pull imports private/rating metadata", () => { var data = new LibraryData(); SyncService.MergeRemote(data, [new RemoteCollection { Subject = Entry().Subject, Type = 2, Rate = 9, Private = true, Tags = ["tag"] }]); Check(data.Entries[0] is { Dirty: false, Private: true, Rate: 9 }); return Task.CompletedTask; });
await Test("Auth absent fails before request", async () => { using var api = new BangumiClient(new FakeHandler(_ => throw new Exception("must not send"))); await ThrowsAsync<InvalidOperationException>(() => api.Me()); });
await Test("Malformed token is rejected without echoing secret", () => { using var api = new BangumiClient(); try { api.SetToken("SYNTHETIC_SECRET\nBAD"); throw new Exception("accepted"); } catch (ArgumentException e) { Check(!e.Message.Contains("SYNTHETIC_SECRET")); } return Task.CompletedTask; });
await Test("Null paged API data is reported safely", async () => { using var api = new BangumiClient(new FakeHandler(_ => FakeHandler.Json("{\"total\":1,\"data\":null}"))); await ThrowsAsync<InvalidDataException>(() => api.Search("test")); });
await Test("Null calendar groups are reported safely", async () => { using var api = new BangumiClient(new FakeHandler(_ => FakeHandler.Json("[{\"weekday\":null,\"items\":null}]"))); await ThrowsAsync<InvalidDataException>(() => api.Calendar()); });
await Test("Progress excludes opening and special episodes", () => { var e = Entry(); e.EpisodeCache = [new() { Id = 1 }, new() { Id = 2, Type = 2 }]; e.Episodes = new() { [1] = EpisodeStatus.Watched, [2] = EpisodeStatus.Watched }; Check(e.LocalWatchedCount == 1); return Task.CompletedTask; });
await Test("Public requests never contain bearer", async () => { using var api = new BangumiClient(new FakeHandler(r => { Check(r.Headers.Authorization is null); return FakeHandler.Json("[]"); })); api.SetToken("TEST_ONLY_FAKE_TOKEN"); await api.Calendar(); });
await Test("Search encodes keyword and selected type safely", async () => { using var api = new BangumiClient(new FakeHandler(r => { var body = r.Content!.ReadAsStringAsync().GetAwaiter().GetResult(); using var json = JsonDocument.Parse(body); Check(json.RootElement.GetProperty("keyword").GetString() == "测试 & / ?"); Check(json.RootElement.GetProperty("filter").GetProperty("type")[0].GetInt32() == 6); Check(r.Method == HttpMethod.Post); return FakeHandler.Json("{\"total\":0,\"data\":[]}"); })); await api.Search(" 测试 & / ? ", type: 6); });
await Test("Episodes paginate and sort", async () => { var calls = 0; using var api = new BangumiClient(new FakeHandler(r => { calls++; return FakeHandler.Json(calls == 1 ? "{\"total\":101,\"data\":[{\"id\":1,\"sort\":2}]}" : "{\"total\":101,\"data\":[{\"id\":2,\"sort\":1}]}"); })); var eps = await api.Episodes(12); Check(calls == 2 && eps.Count == 2 && eps[0].Id == 2); });
await Test("HTTP 401 / 429 errors redact response", async () => { foreach (var status in new[] { HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests }) { using var api = new BangumiClient(new FakeHandler(_ => new HttpResponseMessage(status) { Content = new StringContent("PRIVATE_TEST_RESPONSE") })); try { await api.Calendar(); throw new Exception("expected error"); } catch (HttpRequestException e) { Check(e.StatusCode == status && !e.Message.Contains("PRIVATE_TEST_RESPONSE")); } } });
await Test("Cancellation propagates", async () => { using var api = new BangumiClient(new FakeHandler(_ => throw new OperationCanceledException())); await ThrowsAsync<OperationCanceledException>(() => api.Calendar()); });
await Test("Collection push uses POST and preserves privacy", async () => { using var api = new BangumiClient(new FakeHandler(r => { Check(r.Method == HttpMethod.Post && r.RequestUri!.AbsolutePath == "/v0/users/-/collections/12"); Check(r.Headers.Authorization?.Scheme == "Bearer"); using var json = JsonDocument.Parse(r.Content!.ReadAsStringAsync().Result); Check(json.RootElement.GetProperty("private").GetBoolean()); return new(HttpStatusCode.NoContent); })); api.SetToken("TEST_ONLY_FAKE_TOKEN"); var e = Entry(); e.Private = true; await api.SaveCollection(e); });
await Test("Episode push batches 100 IDs", async () => { var count = 0; using var api = new BangumiClient(new FakeHandler(r => { count++; Check(r.Method == HttpMethod.Patch); return new(HttpStatusCode.NoContent); })); api.SetToken("TEST_ONLY_FAKE_TOKEN"); await api.SaveEpisodes(12, Enumerable.Range(1, 201), EpisodeStatus.Watched); Check(count == 3); });
await Test("Partial sync failure retains unsent episode changes", async () => { var count = 0; using var api = new BangumiClient(new FakeHandler(_ => ++count == 3 ? new(HttpStatusCode.ServiceUnavailable) : new(HttpStatusCode.NoContent))); api.SetToken("TEST_ONLY_FAKE_TOKEN"); var e = Entry(); e.Episodes = new() { [1] = EpisodeStatus.Watched, [2] = EpisodeStatus.Dropped }; e.PendingEpisodes = [1, 2]; var checkpoints = 0; await ThrowsAsync<HttpRequestException>(() => SyncService.Push(api, e, () => checkpoints++)); Check(e.Dirty && e.PendingEpisodes.Count == 1 && checkpoints == 1); });
await Test("Successful sync checkpoints final state", async () => { using var api = new BangumiClient(new FakeHandler(_ => new(HttpStatusCode.NoContent))); api.SetToken("TEST_ONLY_FAKE_TOKEN"); var e = Entry(); e.Episodes[1] = EpisodeStatus.None; e.PendingEpisodes.Add(1); await SyncService.Push(api, e, () => { }); Check(!e.Dirty && e.PendingEpisodes.Count == 0 && e.LastSyncedAt.HasValue); });
if (args.Contains("--live"))
{
    using var live = new BangumiClient();
    await Test("LIVE public calendar", async () => { var days = await live.Calendar(); Check(days.Count == 7); Check(days.Any(d => d.Items.Count > 0)); });
    await Test("LIVE subject and episodes", async () => { var s = await live.Subject(12); var eps = await live.Episodes(12); Check(s.Id == 12 && s.Title.Length > 0 && eps.Count > 0); });
    await Test("LIVE search", async () => { var result = await live.Search("星际牛仔"); Check(result.Total > 0 && result.Data.Count > 0); });
}
Console.WriteLine($"RESULT {passed} passed; {failed} failed");
try { Directory.Delete(folder, true); } catch (IOException) { }
return failed == 0 ? 0 : 1;

sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> handle) : HttpMessageHandler
{
    public static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(handle(request)); }
}
