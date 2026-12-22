using System.IO;
using System.Windows;

namespace VPVIP;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            LogError("DispatcherUnhandledException", args.Exception);
            MessageBox.Show($"VPVIP encountered an error:\n\n{args.Exception.Message}", "VPVIP Error", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
            Shutdown(1);
        };

        try
        {
            base.OnStartup(e);
            var settings = new VPVIP.Services.SettingsService().Load();
            VPVIP.Services.SkinService.ApplySkin(this, settings.Skin);

            var initialFile = e.Args.Length > 0 ? e.Args[0] : null;
            var mainWindow = new MainWindow(initialFile);
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            LogError("StartupException", ex);
            MessageBox.Show($"VPVIP failed to start:\n\n{ex}", "VPVIP Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static void LogError(string kind, Exception ex)
    {
        try
        {
            var logPath = Path.Combine(Path.GetTempPath(), "VPVIP", "startup_error.log");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.AppendAllText(logPath, $"[{DateTime.Now:O}] {kind}: {ex}\n\n");
        }
        catch { }
    }
}
