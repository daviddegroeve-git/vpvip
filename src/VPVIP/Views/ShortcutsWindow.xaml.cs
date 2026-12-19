using System.Windows;

namespace VPVIP.Views;

public partial class ShortcutsWindow : Window
{
    public bool OpenShortcutsPreferencesRequested { get; private set; }

    public ShortcutsWindow() => InitializeComponent();

    private void OpenPreferences_Click(object sender, RoutedEventArgs e)
    {
        OpenShortcutsPreferencesRequested = true;
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
