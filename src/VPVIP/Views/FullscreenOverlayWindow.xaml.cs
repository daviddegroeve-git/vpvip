using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace VPVIP.Views;

public partial class FullscreenOverlayWindow : Window
{
    private readonly MainWindow _host;
    private bool _suppressEvents;

    public bool IsUserDraggingSeek { get; private set; }

    public FullscreenOverlayWindow(MainWindow host)
    {
        InitializeComponent();
        _host = host;
    }

    public void UpdateState(string elapsed, string total, double seekRatio, bool isPlaying, int volume, bool isMuted, string status)
    {
        _suppressEvents = true;
        ElapsedText.Text = elapsed;
        TotalText.Text = total;
        if (!IsUserDraggingSeek)
            OverlaySeekSlider.Value = seekRatio * OverlaySeekSlider.Maximum;
        PlayPauseBtn.Content = isPlaying ? "⏸ Pause" : "▶ Play";
        MuteBtn.Content = isMuted ? "🔇" : "🔊";
        OverlayVolumeSlider.Value = volume;
        StatusText.Text = status;
        _suppressEvents = false;
    }

    private void Prev_Click(object sender, RoutedEventArgs e) => _host.PlayPreviousInFolder();
    private void Rewind_Click(object sender, RoutedEventArgs e) => _host.SeekRelativeSeconds(-1);
    private void PlayPause_Click(object sender, RoutedEventArgs e) => _host.TogglePlayPause();
    private void Forward_Click(object sender, RoutedEventArgs e) => _host.SeekRelativeSeconds(+1);
    private void Next_Click(object sender, RoutedEventArgs e) => _host.PlayNextInFolder();
    private void Mute_Click(object sender, RoutedEventArgs e) => _host.ToggleMute();
    private void ExitFullscreen_Click(object sender, RoutedEventArgs e) => _host.ToggleFullscreen();

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_suppressEvents)
            _host.SetVolume((int)Math.Round(e.NewValue));
    }

    private void SeekSlider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) => IsUserDraggingSeek = true;

    private void SeekSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        IsUserDraggingSeek = false;
        if (sender is Slider s && s.Maximum > 0)
            _host.SeekToRatio(s.Value / s.Maximum);
    }

    private void SeekSlider_LostMouseCapture(object sender, MouseEventArgs e) => IsUserDraggingSeek = false;

    private void Overlay_PreviewKeyDown(object sender, KeyEventArgs e) => _host.HandleShortcutKey(e);

    private void Overlay_MouseWheel(object sender, MouseWheelEventArgs e) => _host.AdjustVolumeByWheel(e.Delta);
}
