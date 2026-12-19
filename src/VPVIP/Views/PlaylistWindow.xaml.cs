using System.ComponentModel;
using System.Windows;

namespace VPVIP.Views;

public partial class PlaylistWindow : Window
{
    public bool AllowRealClose { get; set; }
    public event Action? UserHidden;

    public PlaylistWindow(PlaylistControl control)
    {
        InitializeComponent();
        PlaylistHost.Content = control;
    }

    public void AttachContent(PlaylistControl control) => PlaylistHost.Content = control;
    public void DetachContent() => PlaylistHost.Content = null;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowRealClose)
        {
            e.Cancel = true;
            Hide();
            UserHidden?.Invoke();
            return;
        }

        PlaylistHost.Content = null;
        base.OnClosing(e);
    }
}
