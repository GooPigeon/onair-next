using System.IO;
using System.Windows;

namespace OnAirNext.App;

public partial class App : Application
{
    private Mutex? instance;
    private bool ownsInstance;
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--smoke-test"))
        {
            var index = Array.IndexOf(e.Args, "--smoke-test");
            try { await SmokeTests.Run(e.Args.ElementAtOrDefault(index + 1) ?? "smoke-results"); Shutdown(0); }
            catch (Exception ex) { Directory.CreateDirectory("smoke-results"); File.WriteAllText("smoke-results/failure.txt", ex.ToString()); Shutdown(1); }
            return;
        }
        try
        {
            instance = new Mutex(true, "Local\\OnAirNext-Desktop", out ownsInstance);
            if (!ownsInstance)
            {
                MessageBox.Show("OnAir Next 已在运行，请使用已打开的窗口。", "OnAir Next", MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown(0); return;
            }
            var context = new AppContext();
            MainWindow = new MainWindow(context);
            MainWindow.Show();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {
            MessageBox.Show("无法读取本地记录。请检查文件访问权限或恢复备份。\n\n" + ex.Message, "OnAir Next", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
    protected override void OnExit(ExitEventArgs e)
    {
        if (ownsInstance) instance?.ReleaseMutex();
        instance?.Dispose();
        base.OnExit(e);
    }
}
