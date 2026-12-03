using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using OnAirNext.Core;

namespace OnAirNext.App;

public record SubjectRow(Subject Subject, string Title, string Subtitle, string Meta);
public partial class MainWindow : Window
{
    private readonly AppContext context;
    private string page = "calendar";
    private bool initialized;
    private CancellationTokenSource? operation;
    private int offset, total;
    private string searchQuery = "";
    private int searchType = 2;
    public MainWindow(AppContext context)
    {
        this.context = context;
        InitializeComponent();
        DayFilter.ItemsSource = new[] { "全周", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六", "星期日" };
        DayFilter.SelectedIndex = (int)DateTime.Now.DayOfWeek == 0 ? 7 : (int)DateTime.Now.DayOfWeek;
        StatusFilter.ItemsSource = new[] { "全部状态", "想看", "看过", "在看", "搁置", "抛弃" };
        StatusFilter.SelectedIndex = 0;
        ThemeChoice.SelectedIndex = context.Theme switch { "light" => 1, "dark" => 2, _ => 0 };
        Application.Current.ThemeMode = ThemeChoice.SelectedIndex switch { 1 => ThemeMode.Light, 2 => ThemeMode.Dark, _ => ThemeMode.System };
        initialized = true;
        Navigation.SelectedIndex = 0;
        Loaded += async (_, _) =>
        {
            if (context.StartupNotice is not null) Notice.Text = context.StartupNotice;
            if (!context.OfflineTest) await Refresh();
            else ShowCalendar();
        };
        PreviewKeyDown += async (_, e) =>
        {
            if (e.Key == Key.F5) { e.Handled = true; await Refresh(); }
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { Navigation.SelectedIndex = 2; Query.Focus(); e.Handled = true; }
            else if (e.Key == Key.Escape) operation?.Cancel();
        };
        Closed += (_, _) => { operation?.Cancel(); context.Dispose(); };
    }
    private void Navigate(object sender, SelectionChangedEventArgs e)
    {
        if (!initialized || Navigation.SelectedItem is not ListBoxItem item) return;
        page = (string)item.Tag;
        Heading.Text = page switch { "calendar" => "每日放送", "library" => "我的收藏", "search" => "搜索条目", _ => "设置与关于" };
        CalendarTools.Visibility = page == "calendar" ? Visibility.Visible : Visibility.Collapsed;
        SearchTools.Visibility = page == "search" ? Visibility.Visible : Visibility.Collapsed;
        LibraryTools.Visibility = page == "library" ? Visibility.Visible : Visibility.Collapsed;
        BrowsePanel.Visibility = page == "settings" ? Visibility.Collapsed : Visibility.Visible;
        SettingsPanel.Visibility = page == "settings" ? Visibility.Visible : Visibility.Collapsed;
        Pager.Visibility = Visibility.Collapsed;
        RefreshButton.Visibility = page == "settings" ? Visibility.Collapsed : Visibility.Visible;
        switch (page)
        {
            case "calendar": ShowCalendar(); break;
            case "library": ShowLibrary(); break;
            case "search": SetSubjects([], "输入名称开始搜索。Ctrl+F 可快速打开此页。"); break;
            case "settings": UpdateAccount(); break;
        }
    }
    private void SetSubjects(IEnumerable<Subject> subjects, string empty)
    {
        var list = subjects.ToList();
        Subjects.ItemsSource = list.Select(s => new SubjectRow(s, s.Title, s.Subtitle, s.Meta)).ToList();
        EmptyHint.Text = empty;
        EmptyHint.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    private void ShowCalendar()
    {
        var day = DayFilter.SelectedIndex;
        SetSubjects(context.Calendar.Where(d => day == 0 || d.Weekday.Id == day).SelectMany(d => d.Items).DistinctBy(s => s.Id), "这一天暂无放送记录。点击刷新获取最新日历。");
        if (context.Calendar.Count > 0 && File.Exists(context.CachePath)) Notice.Text = $"放送缓存 · 更新于 {File.GetLastWriteTime(context.CachePath):MM-dd HH:mm} · 双击或按 Enter 查看详情";
    }
    private void ShowLibrary()
    {
        var entries = context.Data.Entries.Where(e => (StatusFilter.SelectedIndex == 0 || (int)e.Status == StatusFilter.SelectedIndex) && e.Subject.Title.Contains(LibraryQuery.Text.Trim(), StringComparison.OrdinalIgnoreCase)).OrderByDescending(e => e.UpdatedAt).ToList();
        Subjects.ItemsSource = entries.Select(e => new SubjectRow(e.Subject, e.Subject.Title, $"{e.StatusText}   ·   {e.ProgressText}   ·   {(e.Dirty ? "待同步" : "已同步")}", e.Subject.Meta)).ToList();
        EmptyHint.Text = "收藏夹为空。可在放送日历或搜索结果中打开详情，添加收藏。";
        EmptyHint.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Notice.Text = $"本地收藏 {context.Data.Entries.Count} 部 · 待同步 {context.Data.Entries.Count(e => e.Dirty)} 部";
    }
    private void FilterChanged(object sender, SelectionChangedEventArgs e) { if (initialized) { if (page == "calendar") ShowCalendar(); else if (page == "library") ShowLibrary(); } }
    private void LibraryQueryChanged(object sender, TextChangedEventArgs e) { if (initialized && page == "library") ShowLibrary(); }
    private async Task Run(Func<CancellationToken, Task> action)
    {
        if (operation is not null) return;
        using var cancellation = new CancellationTokenSource();
        operation = cancellation;
        Navigation.IsEnabled = SearchTools.IsEnabled = LibraryTools.IsEnabled = RefreshButton.IsEnabled = SettingsPanel.IsEnabled = false;
        BusyBar.Visibility = Visibility.Visible;
        CancelButton.Visibility = Visibility.Visible;
        try { await action(cancellation.Token); }
        catch (OperationCanceledException) { Notice.Text = cancellation.IsCancellationRequested ? "已取消。已保存的本地记录保持可用。" : "连接超时，可稍后重试或使用离线记录。"; }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { Notice.Text = ex is HttpRequestException { StatusCode: null } ? "网络连接失败。可使用本地记录，或稍后刷新重试。" : ex.Message; }
        finally
        {
            operation = null;
            Navigation.IsEnabled = SearchTools.IsEnabled = LibraryTools.IsEnabled = RefreshButton.IsEnabled = SettingsPanel.IsEnabled = true;
            BusyBar.Visibility = CancelButton.Visibility = Visibility.Collapsed;
        }
    }
    private Task Refresh() => Run(async ct =>
    {
        if (page == "calendar")
        {
            Notice.Text = "正在获取放送日历…";
            var days = await context.Api.Calendar(ct);
            context.Calendar = days;
            context.SaveCalendar();
            ShowCalendar();
        }
        else if (page == "library") ShowLibrary();
        else if (page == "search" && searchQuery.Length > 0) await LoadSearch(ct);
    });
    private async void RefreshClick(object sender, RoutedEventArgs e) => await Refresh();
    private void CancelClick(object sender, RoutedEventArgs e) => operation?.Cancel();
    private async Task StartSearch()
    {
        if (operation is not null) return;
        searchQuery = Query.Text.Trim(); offset = 0;
        searchType = int.Parse((string)((ComboBoxItem)SearchType.SelectedItem).Tag);
        if (searchQuery.Length == 0) { SetSubjects([], "请输入搜索关键词。"); Pager.Visibility = Visibility.Collapsed; return; }
        await Run(LoadSearch);
    }
    private async Task LoadSearch(CancellationToken ct)
    {
        Notice.Text = $"正在搜索“{searchQuery}”…";
        var result = await context.Api.Search(searchQuery, offset, searchType, ct);
        total = result.Total;
        SetSubjects(result.Data, "没有找到匹配条目。试试原文名称或减少关键词。");
        Pager.Visibility = total > 20 ? Visibility.Visible : Visibility.Collapsed;
        PreviousButton.IsEnabled = offset > 0;
        NextButton.IsEnabled = offset + 20 < total;
        PageText.Text = $"第 {offset / 20 + 1} 页 / {Math.Max(1, (total + 19) / 20)} 页";
        Notice.Text = $"找到 {total} 个条目 · 数据来自 Bangumi";
    }
    private async void SearchClick(object sender, RoutedEventArgs e) => await StartSearch();
    private async void SearchKeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; await StartSearch(); } }
    private async void PreviousClick(object sender, RoutedEventArgs e) { if (operation is null && offset > 0) { offset -= 20; await Run(LoadSearch); } }
    private async void NextClick(object sender, RoutedEventArgs e) { if (operation is null && offset + 20 < total) { offset += 20; await Run(LoadSearch); } }
    private void OpenDetails(object sender, RoutedEventArgs e) { if ((sender as Button)?.Tag is Subject subject) Open(subject); }
    private void OpenDoubleClick(object sender, MouseButtonEventArgs e) { if (Subjects.SelectedItem is SubjectRow row && e.OriginalSource is not Button) Open(row.Subject); }
    private void OpenKeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter && Subjects.SelectedItem is SubjectRow row) { e.Handled = true; Open(row.Subject); } }
    private void Open(Subject subject)
    {
        if (operation is not null) return;
        var existing = context.Data.Entries.Find(e => e.Subject.Id == subject.Id);
        var dialog = new DetailWindow(context, existing?.Subject ?? subject) { Owner = this };
        dialog.ShowDialog();
        if (page == "library") ShowLibrary();
    }
    private void UpdateAccount() => AccountText.Text = !context.Api.IsConnected ? "未连接 · 可使用离线收藏与公开放送日历" : context.Username.Length > 0 ? $"已连接：{context.Username}" : "已保存令牌 · 连接后拉取可验证当前账户";
    private void TokenLinkClick(object sender, RoutedEventArgs e) => TryOpen("https://next.bgm.tv/demo/access-token");
    private void OriginalLinkClick(object sender, RoutedEventArgs e) => TryOpen("https://bangumi.tv/onair");
    private void TryOpen(string url) { try { AppContext.OpenLink(url); } catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or ArgumentException) { Notice.Text = ex.Message; } }
    private async void ConnectClick(object sender, RoutedEventArgs e)
    {
        var token = TokenInput.Password.Trim();
        TokenInput.Clear();
        if (token.Length == 0) { Notice.Text = "请先粘贴个人访问令牌。"; return; }
        await Run(async ct =>
        {
            using var candidate = new BangumiClient(); candidate.SetToken(token);
            var me = await candidate.Me(ct);
            TokenVault.Save(Path.Combine(context.Folder, "account.bin"), token);
            context.Api.SetToken(token); context.Username = me.Username;
            UpdateAccount(); Notice.Text = $"已连接 {me.Nickname}（{me.Username}）。收藏修改需手动上传。";
        });
    }
    private void DisconnectClick(object sender, RoutedEventArgs e)
    {
        try { var path = Path.Combine(context.Folder, "account.bin"); if (File.Exists(path)) File.Delete(path); context.Api.SetToken(null); context.Username = ""; TokenInput.Clear(); UpdateAccount(); Notice.Text = "已断开，已保存的本地收藏仍可使用。"; }
        catch (IOException ex) { Notice.Text = ex.Message; }
    }
    private async void PullClick(object sender, RoutedEventArgs e) => await Run(async ct =>
    {
        var me = await context.Api.Me(ct); context.Username = me.Username;
        Notice.Text = $"正在读取 {me.Username} 的收藏…";
        var remote = await context.Api.Collections(me.Username, ct);
        var count = SyncService.MergeRemote(context.Data, remote);
        context.Save(); ShowLibrary();
        Notice.Text = $"已读取 {me.Username} 的 {count} 条收藏；保留本地待同步修改。打开条目可拉取章节进度。";
    });
    private async void PushClick(object sender, RoutedEventArgs e)
    {
        if (!context.Api.IsConnected) { Notice.Text = "请在设置中连接 Bangumi 账户。"; return; }
        await Run(async ct =>
        {
            var me = await context.Api.Me(ct); context.Username = me.Username;
            var pending = context.Data.Entries.Where(x => x.Dirty).ToList();
            if (pending.Count == 0) { Notice.Text = "没有待同步的修改。"; return; }
            if (MessageBox.Show(this, $"将 {pending.Count} 部作品的本地收藏和章节修改上传至 {me.Nickname}（{me.Username}）？\n云端相应字段将采用本地记录。", "上传收藏", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            int count = 0;
            foreach (var entry in pending) { Notice.Text = $"正在上传 {++count}/{pending.Count}：{entry.Subject.Title}"; await SyncService.Push(context.Api, entry, context.Save, ct); }
            ShowLibrary(); Notice.Text = $"已上传 {count} 部作品至 {me.Username}。";
        });
    }
    private void ThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!initialized) return;
        Application.Current.ThemeMode = ThemeChoice.SelectedIndex switch { 1 => ThemeMode.Light, 2 => ThemeMode.Dark, _ => ThemeMode.System };
        context.Theme = ThemeChoice.SelectedIndex switch { 1 => "light", 2 => "dark", _ => "system" };
        try { context.SavePreferences(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Notice.Text = "无法保存主题设置：" + ex.Message; }
    }
    private void ExportClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "OnAir 收藏备份 (*.json)|*.json", FileName = "OnAirNext-backup.json" };
        if (dialog.ShowDialog(this) != true) return;
        try { File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(context.Data, LibraryStore.Json)); Notice.Text = "备份已导出。文件包含你的收藏和评论，请妥善保管。"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Notice.Text = ex.Message; }
    }
    private void ImportClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "OnAir 收藏备份 (*.json)|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            if (new FileInfo(dialog.FileName).Length > 32 * 1024 * 1024) throw new InvalidDataException("备份超过 32 MB 限制。");
            var data = LibraryStore.Parse(File.ReadAllText(dialog.FileName));
            context.Store.Merge(context.Data, data); context.Save(); Notice.Text = $"已合并 {data.Entries.Count} 条记录，保留较新内容。导入记录仅保存在本地。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { Notice.Text = "导入失败：" + ex.Message; }
    }
    private void ClearCacheClick(object sender, RoutedEventArgs e)
    {
        try { if (File.Exists(context.CachePath)) File.Delete(context.CachePath); context.Calendar.Clear(); Notice.Text = "已清除放送缓存，收藏保持可用。"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Notice.Text = ex.Message; }
    }
    private void OpenMediaClick(object sender, RoutedEventArgs e) { new PlayerWindow { Owner = this }.Show(); }
}
