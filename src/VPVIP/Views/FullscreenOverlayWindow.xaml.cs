using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Animation;
using VPVIP.Models;

namespace VPVIP.Views;

public partial class FullscreenOverlayWindow : Window
{
    private readonly MainWindow _host;
    private bool _suppressEvents;
    private int _animVersion;
    private WindowViewMode _currentViewMode = WindowViewMode.Normal;

    public bool IsUserDraggingSeek { get; private set; }
    public bool IsViewMenuOpen { get; private set; }

    public FullscreenOverlayWindow(MainWindow host)
    {
        InitializeComponent();
        _host = host;
    }

    public void ShowAnimated()
    {
        _animVersion++;
        if (!IsVisible)
        {
            RootBorder.Opacity = 0;
            RootTranslate.Y = 24;
            Show();
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        var duration = TimeSpan.FromMilliseconds(180);

        RootBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(1, duration) { EasingFunction = ease });
        RootTranslate.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
    }

    public void HideAnimated()
    {
        if (!IsVisible)
            return;

        int version = ++_animVersion;
        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        var duration = TimeSpan.FromMilliseconds(160);

        var fade = new DoubleAnimation(0, duration) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            if (_animVersion == version)
                Hide();
        };

        RootBorder.BeginAnimation(OpacityProperty, fade);
        RootTranslate.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation(20, duration) { EasingFunction = ease });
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

    public void UpdateViewState(WindowViewMode viewMode, bool isFullscreen)
    {
        _currentViewMode = viewMode;
        FullscreenBtn.Content = isFullscreen ? "⛶ Exit" : "⛶ Fullscreen";
    }

    private void Prev_Click(object sender, RoutedEventArgs e) => _host.PlayPreviousInFolder();
    private void Rewind_Click(object sender, RoutedEventArgs e) => _host.SeekRelativeSeconds(-1);
    private void PlayPause_Click(object sender, RoutedEventArgs e) => _host.TogglePlayPause();
    private void Forward_Click(object sender, RoutedEventArgs e) => _host.SeekRelativeSeconds(+1);
    private void Next_Click(object sender, RoutedEventArgs e) => _host.PlayNextInFolder();
    private void Mute_Click(object sender, RoutedEventArgs e) => _host.ToggleMute();
    private void ExitFullscreen_Click(object sender, RoutedEventArgs e) => _host.ToggleFullscreen();

    private void View_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = ViewBtn,
            Placement = PlacementMode.Top
        };

        menu.Items.Add(CreateViewMenuItem("Normal", WindowViewMode.Normal));
        menu.Items.Add(CreateViewMenuItem("Minimal Mode", WindowViewMode.Minimal));
        menu.Items.Add(CreateViewMenuItem("Video Frame", WindowViewMode.VideoFrame));

        IsViewMenuOpen = true;
        menu.Closed += (_, _) => IsViewMenuOpen = false;
        menu.IsOpen = true;
    }

    private MenuItem CreateViewMenuItem(string header, WindowViewMode mode)
    {
        var item = new MenuItem
        {
            Header = header,
            IsCheckable = true,
            IsChecked = _currentViewMode == mode
        };
        item.Click += (_, _) => _host.SelectViewFromOverlay(mode);
        return item;
    }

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

    private void ElapsedText_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _host.ToggleRemainingTimeDisplay();
    }
}
