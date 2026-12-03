using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using OnAirNext.Core;

namespace OnAirNext.App;

public record EpisodeRow(Episode Episode, string Title, string Meta);
public partial class DetailWindow : Window
{
    private readonly AppContext context;
    private Subject subject;
    private LibraryEntry draft;
    private List<Episode> episodes;
    private CancellationTokenSource? operation;
    public DetailWindow(AppContext context, Subject subject)
    {
        this.context = context; this.subject = subject;
        draft = context.Data.Entries.Find(e => e.Subject.Id == subject.Id) ?? new LibraryEntry { Subject = subject };
        episodes = draft.EpisodeCache.ToList();
        InitializeComponent();
        CollectionChoice.ItemsSource = Enumerable.Range(1, 5).Select(x => StatusNames.Collection((CollectionStatus)x));
        CollectionChoice.SelectedIndex = (int)draft.Status - 1;
        RatingChoice.ItemsSource = Enumerable.Range(0, 11).Select(x => x == 0 ? "未评分" : $"{x} 分"); RatingChoice.SelectedIndex = draft.Rate;
        TagsInput.Text = string.Join(" ", draft.Tags); CommentInput.Text = draft.Comment; PrivateChoice.IsChecked = draft.Private;
        EpisodeChoice.ItemsSource = Enumerable.Range(0, 4).Select(x => StatusNames.Episode((EpisodeStatus)x)); EpisodeChoice.SelectedIndex = 2;
        UpdateSubject(); UpdateEpisodes();
        Loaded += async (_, _) => { if (!context.OfflineTest) await LoadDetails(); };
        Closed += (_, _) => operation?.Cancel();
    }
    private void UpdateSubject()
    {
        Title = subject.Title + " · OnAir Next";
        SubjectTitle.Text = subject.Title; SubjectSubtitle.Text = subject.Subtitle; SubjectMeta.Text = subject.Meta;
        Summary.Text = string.IsNullOrWhiteSpace(subject.Summary) ? "暂无简介。" : subject.Summary;
    }
    private void UpdateEpisodes()
    {
        var selectedId = (EpisodeList.SelectedItem as EpisodeRow)?.Episode.Id;
        EpisodeList.ItemsSource = episodes.Select(e => new EpisodeRow(e, e.Title, $"{e.Airdate}   ·   {StatusNames.Episode(draft.Episodes.GetValueOrDefault(e.Id))}")).ToList();
        if (selectedId.HasValue) EpisodeList.SelectedItem = EpisodeList.Items.Cast<EpisodeRow>().FirstOrDefault(e => e.Episode.Id == selectedId.Value);
        ProgressText.Text = draft.ProgressText;
        MarkButton.IsEnabled = ThroughButton.IsEnabled = DiscussButton.IsEnabled = EpisodeList.SelectedItem is EpisodeRow;
    }
    private async Task Run(Func<CancellationToken, Task> action)
    {
        if (operation is not null) return;
        using var cancel = new CancellationTokenSource(); operation = cancel;
        DetailsTabs.IsEnabled = false; CancelButton.Visibility = Visibility.Visible;
        try { await action(cancel.Token); }
        catch (OperationCanceledException) { DetailNotice.Text = "请求已取消或超时，本地内容仍可使用。"; }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or InvalidDataException or InvalidOperationException or ArgumentException or UnauthorizedAccessException)
        { DetailNotice.Text = ex is HttpRequestException { StatusCode: null } ? "网络连接失败，已保留本地记录。" : ex.Message; }
        finally { operation = null; DetailsTabs.IsEnabled = true; CancelButton.Visibility = Visibility.Collapsed; }
    }
    private Task LoadDetails() => Run(async ct =>
    {
        DetailNotice.Text = "正在读取条目与章节…";
        subject = await context.Api.Subject(subject.Id, ct); UpdateSubject();
        episodes = await context.Api.Episodes(subject.Id, ct);
        draft.Subject = subject; draft.EpisodeCache = episodes;
        if (context.Data.Entries.Contains(draft)) context.Save();
        UpdateEpisodes(); DetailNotice.Text = "详情已更新。章节标记保存在本地，可手动上传。";
    });
    internal void SaveLocal()
    {
        draft.Subject = subject; draft.Status = (CollectionStatus)(CollectionChoice.SelectedIndex + 1); draft.Rate = RatingChoice.SelectedIndex;
        draft.Tags = TagsInput.Text.Split([' ', ',', '，', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
        draft.Comment = CommentInput.Text; draft.Private = PrivateChoice.IsChecked == true; draft.EpisodeCache = episodes;
        draft.Dirty = true; draft.UpdatedAt = DateTimeOffset.UtcNow;
        if (!context.Data.Entries.Contains(draft)) context.Data.Entries.Add(draft);
        context.Save(); DetailNotice.Text = "已保存到本地 · 等待手动上传";
    }
    private void SaveLocalClick(object sender, RoutedEventArgs e) => LocalAction(SaveLocal);
    private void LocalAction(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { DetailNotice.Text = "保存失败：" + ex.Message; }
    }
    private async void SyncClick(object sender, RoutedEventArgs e)
    {
        if (!context.Api.IsConnected) { DetailNotice.Text = "请先在主窗口设置中连接 Bangumi 账户。"; return; }
        await Run(async ct =>
        {
            SaveLocal();
            var me = await context.Api.Me(ct); context.Username = me.Username;
            if (MessageBox.Show(this, $"将“{subject.Title}”的收藏与修改过的章节上传至 {me.Nickname}（{me.Username}）？", "上传此条目", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            await SyncService.Push(context.Api, draft, context.Save, ct); DetailNotice.Text = $"已上传至 {me.Username}。";
        });
    }
    private async void PullEpisodesClick(object sender, RoutedEventArgs e) => await Run(async ct =>
    {
        if (draft.PendingEpisodes.Count > 0) { DetailNotice.Text = "此条目有尚未上传的章节修改。请先上传，再拉取云端进度。"; return; }
        var remote = await context.Api.EpisodeCollection(subject.Id, ct);
        var merged = remote.Where(x => Enum.IsDefined((EpisodeStatus)x.Type)).ToDictionary(x => x.Episode.Id, x => (EpisodeStatus)x.Type);
        draft.Episodes = merged;
        draft.RemoteWatchedCount = remote.Count(x => x.Episode.Type == 0 && x.Type == (int)EpisodeStatus.Watched);
        SaveLocal(); UpdateEpisodes(); DetailNotice.Text = "已读取云端章节进度；收藏资料仍保留本地编辑。";
    });
    private void EpisodeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MarkButton is null) return;
        MarkButton.IsEnabled = ThroughButton.IsEnabled = DiscussButton.IsEnabled = EpisodeList.SelectedItem is EpisodeRow;
        if (EpisodeList.SelectedItem is EpisodeRow row) EpisodeChoice.SelectedIndex = (int)draft.Episodes.GetValueOrDefault(row.Episode.Id);
    }
    private void MarkClick(object sender, RoutedEventArgs e) => LocalAction(() =>
    {
        if (EpisodeList.SelectedItem is not EpisodeRow row) return;
        draft.Episodes[row.Episode.Id] = (EpisodeStatus)EpisodeChoice.SelectedIndex; draft.PendingEpisodes.Add(row.Episode.Id);
        SaveLocal(); UpdateEpisodes();
    });
    private void ThroughClick(object sender, RoutedEventArgs e) => LocalAction(() =>
    {
        if (EpisodeList.SelectedItem is not EpisodeRow row) return;
        Safety.MarkThrough(draft, episodes, row.Episode); SaveLocal(); UpdateEpisodes();
    });
    private void OpenLink(string link)
    {
        try { AppContext.OpenLink(link); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or ArgumentException) { DetailNotice.Text = ex.Message; }
    }
    private void WebsiteClick(object sender, RoutedEventArgs e) => OpenLink($"https://bgm.tv/subject/{subject.Id}{(sender as Button)?.Tag}");
    private void DiscussClick(object sender, RoutedEventArgs e) { if (EpisodeList.SelectedItem is EpisodeRow row) OpenLink($"https://bgm.tv/ep/{row.Episode.Id}"); }
    private void PlayerClick(object sender, RoutedEventArgs e) => new PlayerWindow { Owner = this }.Show();
    private void SourceClick(object sender, RoutedEventArgs e) => OpenLink(SourceInput.Text.Trim());
    private void CancelClick(object sender, RoutedEventArgs e) => operation?.Cancel();
}
