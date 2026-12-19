using System.Windows;

namespace VPVIP;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var initialFile = e.Args.Length > 0 ? e.Args[0] : null;
        var mainWindow = new MainWindow(initialFile);
        mainWindow.Show();
    }
}
