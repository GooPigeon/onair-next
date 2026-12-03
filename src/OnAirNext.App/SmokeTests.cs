using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OnAirNext.Core;

namespace OnAirNext.App;

internal static class SmokeTests
{
    public static async Task Run(string output)
    {
        output = Path.GetFullPath(output); Directory.CreateDirectory(output);
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var results = new List<string>();
        void Check(bool condition, string test) { if (!condition) throw new Exception(test); results.Add("PASS " + test); }
        using var context = new AppContext(Path.Combine(output, "test-profile"), offlineTest: true);
        Application.Current.ThemeMode = ThemeMode.Light;
        var subject = new Subject { Id = 9000001, Name = "Synthetic sample · not a real Bangumi record", NameCn = "测试番剧：新的旅程", Summary = "此条目仅用于界面测试，不会上传到 Bangumi。\n\n在桌面整理收藏、记录每集进度，让追番回归简单。", Eps = 12, Date = "2026-12-04", Rating = new Rating(8.5) };
        var entry = SyncService.GetOrAdd(context.Data, subject);
        entry.EpisodeCache = Enumerable.Range(1, 12).Select(i => new Episode { Id = 9000100 + i, Sort = i, NameCn = "测试章节 " + i, Airdate = "2026-12-04" }).ToList();
        context.Calendar = Enumerable.Range(1, 7).Select(i => new CalendarDay(new Weekday(i, "星期" + i), [subject])).ToList();
        context.Save();
        var main = new MainWindow(context); main.Show(); await Flush();
        Check(main.IsVisible && main.Subjects.Items.Count == 1, "Main window loads calendar fixture");
        await Capture(main, Path.Combine(output, "01-calendar-light.png"));
        main.Navigation.SelectedIndex = 1; await Flush(); Check(main.Subjects.Items.Count == 1, "Library navigation");
        Check(((SubjectRow)main.Subjects.Items[0]).Title == subject.Title, "Library title remains intact");
        main.StatusFilter.SelectedIndex = 1; Check(main.Subjects.Items.Count == 0, "Library status filter");
        main.StatusFilter.SelectedIndex = 0; Check(main.Subjects.Items.Count == 1, "Library filter reset");
        var detail = new DetailWindow(context, subject) { Owner = main }; detail.Show(); await Flush();
        detail.CollectionChoice.SelectedIndex = 2; detail.RatingChoice.SelectedIndex = 8; detail.TagsInput.Text = "测试, 测试 追番"; detail.CommentInput.Text = "Synthetic smoke test";
        detail.SaveButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(context.Store.Load().Entries[0].Rate == 8 && entry.Tags.Count == 2, "Save collection metadata and deduplicate tags");
        detail.DetailsTabs.SelectedIndex = 1; detail.EpisodeList.SelectedIndex = 2;
        detail.ThroughButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(entry.Episodes.Count == 3 && entry.PendingEpisodes.Count == 3, "Mark watched through selected episode");
        detail.EpisodeList.SelectedIndex = 0; detail.EpisodeChoice.SelectedIndex = 0; detail.MarkButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(entry.Episodes[9000101] == EpisodeStatus.None, "Clear episode status");
        await Capture(detail, Path.Combine(output, "02-episodes-light.png"));
        detail.DetailsTabs.SelectedIndex = 0; await Capture(detail, Path.Combine(output, "02b-overview-light.png"));
        detail.DetailsTabs.SelectedIndex = 2; detail.SourceInput.Text = "javascript:alert(1)";
        // Validate through the same core guard; never launch an unsafe source.
        try { Safety.HttpsLink(detail.SourceInput.Text); throw new Exception("unsafe source accepted"); } catch (ArgumentException) { results.Add("PASS Unsafe playback URL blocked"); }
        detail.Close();
        main.Navigation.SelectedIndex = 3; main.ThemeChoice.SelectedIndex = 2; await Flush();
        Check(Application.Current.ThemeMode == ThemeMode.Dark, "Native Fluent dark mode switch");
        using (var reload = new AppContext(context.Folder, offlineTest: true)) Check(reload.Theme == "dark", "Theme preference persists");
        await Capture(main, Path.Combine(output, "03-settings-dark.png"));
        main.Width = 800; main.Height = 560; await Capture(main, Path.Combine(output, "04-minimum-window-dark.png"));
        Check(main.ActualWidth >= main.MinWidth, "Minimum window layout");
        var vault = Path.Combine(output, "test-profile", "test-vault.bin"); TokenVault.Save(vault, "SYNTHETIC-TEST-ONLY");
        Check(TokenVault.Read(vault) == "SYNTHETIC-TEST-ONLY" && !System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(vault)).Contains("SYNTHETIC"), "Windows DPAPI token round trip and no plaintext");
        var player = new PlayerWindow { Owner = main }; player.Show(); player.Volume.Value = 0;
        var wave = Path.Combine(output, "test-tone.wav"); MakeWave(wave); player.OpenFile(wave);
        var deadline = DateTime.UtcNow.AddSeconds(12);
        while (!player.Opened && player.PlaybackError is null && DateTime.UtcNow < deadline) await Task.Delay(200);
        Check(player.Opened, "Windows media engine opens generated local WAV");
        player.PlayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Check(player.PlayButton.Content.ToString() == "播放", "Player pause");
        player.PlayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Check(player.PlayButton.Content.ToString() == "暂停", "Player resume");
        await Capture(player, Path.Combine(output, "05-player-dark.png")); player.Close();
        Check(context.Store.Load().Entries[0].Episodes.Count == 3, "Persisted episode state survives reload");
        File.WriteAllLines(Path.Combine(output, "ui-smoke.txt"), results.Append($"RESULT {results.Count} passed; 0 failed"));
        main.Close();
    }
    private static async Task Flush() { await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); await Task.Delay(150); }
    private static async Task Capture(Window window, string path)
    {
        await Flush(); window.UpdateLayout();
        var width = (int)window.ActualWidth; var height = (int)window.ActualHeight;
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        // DWM's Mica backdrop is outside the WPF visual tree. Composite the visual
        // over the corresponding opaque base for a readable in-process capture.
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(new SolidColorBrush(Application.Current.ThemeMode == ThemeMode.Dark ? Color.FromRgb(32,32,32) : Color.FromRgb(243,243,243)), null, new Rect(0,0,width,height));
            drawing.DrawRectangle(new VisualBrush(window), null, new Rect(0,0,width,height));
        }
        bitmap.Render(visual); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }
    private static void MakeWave(string path)
    {
        using var w = new BinaryWriter(File.Create(path));
        const int samples = 44100 * 5; w.Write("RIFF"u8); w.Write(36 + samples * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(44100); w.Write(88200); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(samples * 2); for (int i = 0; i < samples; i++) w.Write((short)0);
    }
}
