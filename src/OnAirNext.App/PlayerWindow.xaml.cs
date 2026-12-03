using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

namespace OnAirNext.App;

public partial class PlayerWindow : Window
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private bool playing, seeking, opened;
    internal bool Opened => opened;
    internal string? PlaybackError { get; private set; }
    public PlayerWindow()
    {
        InitializeComponent();
        Media.Volume = Volume.Value;
        timer.Tick += (_, _) => { if (opened && !seeking) Seek.Value = Media.Position.TotalSeconds; TimeText.Text = $"{Format(Media.Position)} / {(Media.NaturalDuration.HasTimeSpan ? Format(Media.NaturalDuration.TimeSpan) : "--:--")}"; };
        timer.Start();
        Closed += (_, _) => { timer.Stop(); Media.Close(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Space && e.OriginalSource is not Slider) { Toggle(); e.Handled = true; } };
    }
    private static string Format(TimeSpan value) => value.TotalHours >= 1 ? value.ToString(@"h\:mm\:ss") : value.ToString(@"mm\:ss");
    private void OpenClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "媒体文件|*.mp4;*.m4v;*.wmv;*.avi;*.mkv;*.mp3;*.wav;*.wma|所有文件|*.*" };
        if (dialog.ShowDialog(this) == true) OpenFile(dialog.FileName);
    }
    internal void OpenFile(string path)
    {
        if (!File.Exists(path)) { FileTitle.Text = "找不到此文件。"; return; }
        opened = false; playing = false; PlaybackError = null; PlayButton.IsEnabled = Seek.IsEnabled = false;
        Media.Close(); Media.Source = new Uri(Path.GetFullPath(path)); Media.Play(); playing = true;
        FileTitle.Text = Path.GetFileName(path); PlayButton.Content = "暂停";
    }
    private void MediaOpened(object sender, RoutedEventArgs e) { opened = true; PlayButton.IsEnabled = true; Seek.IsEnabled = Media.NaturalDuration.HasTimeSpan; Seek.Maximum = Media.NaturalDuration.HasTimeSpan ? Math.Max(1, Media.NaturalDuration.TimeSpan.TotalSeconds) : 1; }
    private void MediaFailed(object sender, ExceptionRoutedEventArgs e) { opened = playing = false; PlayButton.IsEnabled = Seek.IsEnabled = false; PlaybackError = "无法播放此媒体，请检查文件或 Windows 编解码器。"; FileTitle.Text = PlaybackError; }
    private void MediaEnded(object sender, RoutedEventArgs e) { playing = false; PlayButton.Content = "播放"; Media.Stop(); Seek.Value = 0; }
    private void Toggle() { if (!opened) return; if (playing) Media.Pause(); else Media.Play(); playing = !playing; PlayButton.Content = playing ? "暂停" : "播放"; }
    private void PlayClick(object sender, RoutedEventArgs e) => Toggle();
    private void StopClick(object sender, RoutedEventArgs e) { Media.Stop(); playing = false; Seek.Value = 0; PlayButton.Content = "播放"; }
    private void SeekStart(object sender, MouseButtonEventArgs e) => seeking = true;
    private void SeekEnd(object sender, MouseButtonEventArgs e) { if (opened) Media.Position = TimeSpan.FromSeconds(Seek.Value); seeking = false; }
    private void SeekKey(object sender, KeyEventArgs e) { if (opened) Media.Position = TimeSpan.FromSeconds(Seek.Value); }
    private void VolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e) { if (Media is not null) Media.Volume = e.NewValue; }
}
