using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using Microsoft.Win32;
using VPVIP.Models;
using VPVIP.Services;
using VPVIP.Views;

namespace VPVIP;

public partial class MainWindow : Window
{
    private readonly SettingsService _settingsService = new();
    private readonly FolderNavigationService _folderNav = new();
    private readonly DispatcherTimer _uiTimer;
    private readonly DispatcherTimer _overlayHideTimer;
    private readonly DispatcherTimer _osdTimer;
    private readonly DispatcherTimer _hudReticleHideTimer;
    private readonly DispatcherTimer _minimalMenuHideTimer;
    private readonly DispatcherTimer _fullscreenPlaylistHideTimer;
    private readonly DispatcherTimer _resumePromptTimer;
    private readonly string? _initialFile;

    private LibVLC? _libVlc;
    private LibVLCSharp.Shared.MediaPlayer? _mediaPlayer;
    private AppSettings _settings = new();
    private string? _currentFilePath;
    private bool _isDraggingSeek;
    private bool _suppressVolumeEvent;
    private bool _isFullscreen;
    private WindowState _savedWindowState;
    private WindowStyle _savedWindowStyle;
    private ResizeMode _savedResizeMode;
    private FullscreenOverlayWindow? _overlayWindow;
    private PlaylistControl? _playlistControl;
    private PlaylistWindow? _playlistWindow;
    private bool _isPlaylistVisible;
    private bool _isPlaylistPinned;
    private long _subtitleDelayUs;
    private string? _attachedSubtitlePath;
    private string? _selectedAspectRatioTag;
    private bool _pauseAfterNextLoad;
    private long? _pendingResumePositionMs;
    private string? _pendingResumeFilePath;
    private string? _pendingResumeFolderPath;
    private enum PointerClickTarget { None, Surface, LeftSeek, RightSeek }

    private readonly VideoPointerGestureTracker _pointerTracker = new(
        SystemParameters.MinimumHorizontalDragDistance,
        SystemParameters.MinimumVerticalDragDistance);
    private PointerClickTarget _pendingPointerTarget;

    public WindowViewMode CurrentViewMode { get; private set; } = WindowViewMode.Normal;
    private bool UsesFloatingOverlay => _isFullscreen || CurrentViewMode == WindowViewMode.VideoFrame;

    private long? _pendingSeekAfterLoadMs;
    private int _positionSaveTickCounter;

    public MainWindow(string? initialFile = null)
    {
        InitializeComponent();
        _initialFile = initialFile;

        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _uiTimer.Tick += UiTimer_Tick;

        _overlayHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _overlayHideTimer.Tick += (_, _) =>
        {
            _overlayHideTimer.Stop();
            if (UsesFloatingOverlay && _overlayWindow is not null &&
                !_overlayWindow.IsMouseOver && !_overlayWindow.IsViewMenuOpen)
            {
                _overlayWindow.HideAnimated();
                if (_isFullscreen)
                    SetVideoCursorHidden(true);
            }
        };

        _osdTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        _osdTimer.Tick += (_, _) =>
        {
            _osdTimer.Stop();
            OsdBanner.Visibility = Visibility.Collapsed;
        };

        _hudReticleHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _hudReticleHideTimer.Tick += (_, _) =>
        {
            _hudReticleHideTimer.Stop();
            var fadeOut = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(300));
            HudReticleGrid.BeginAnimation(OpacityProperty, fadeOut);
        };

        _minimalMenuHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _minimalMenuHideTimer.Tick += (_, _) =>
        {
            if (CurrentViewMode != WindowViewMode.Minimal || _isFullscreen)
            {
                _minimalMenuHideTimer.Stop();
                return;
            }
            bool anySubmenuOpen = MainMenu.Items.OfType<MenuItem>().Any(m => m.IsSubmenuOpen);
            if (!TopMenuBar.IsMouseOver && !anySubmenuOpen && !TopMenuBar.IsKeyboardFocusWithin)
            {
                _minimalMenuHideTimer.Stop();
                TopMenuBar.Visibility = Visibility.Collapsed;
            }
        };

        _fullscreenPlaylistHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _fullscreenPlaylistHideTimer.Tick += (_, _) =>
        {
            _fullscreenPlaylistHideTimer.Stop();
            if (_isPlaylistVisible && !_settings.PlaylistDetached && !_isPlaylistPinned && !DockedPlaylistHost.IsMouseOver)
                HideDockedPlaylistUi();
        };

        _resumePromptTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _resumePromptTimer.Tick += (_, _) => DismissResumePrompt();

        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        var libvlcPath = Path.Combine(
            AppContext.BaseDirectory,
            "libvlc",
            Environment.Is64BitProcess ? "win-x64" : "win-x86");
        Core.Initialize(Directory.Exists(libvlcPath) ? libvlcPath : null);
        _settings = await _settingsService.LoadAsync();
        InitializeLibVlcPlayer();

        ApplySettingsToUi();

        if (!_settings.HasCompletedOnboarding)
            RunFirstLaunchWizard();

        InitializePlaylist();

        if (!string.IsNullOrWhiteSpace(_initialFile) && File.Exists(_initialFile))
        {
            if (string.Equals(Path.GetExtension(_initialFile), ".vip", StringComparison.OrdinalIgnoreCase))
                await OpenVipPlaylistAsync(_initialFile);
            else
                OpenMedia(_initialFile);
        }
    }

    private void InitializePlaylist()
    {
        _playlistControl = new PlaylistControl();
        _playlistControl.PlayRequested += path => OpenMedia(path);
        _playlistControl.DetachOrDockRequested += TogglePlaylistDetached;
        _playlistControl.CloseRequested += HidePlaylist;
        _playlistControl.PinToggled += pinned =>
        {
            _isPlaylistPinned = pinned;
            if (pinned)
                _fullscreenPlaylistHideTimer.Stop();
            else if (_isPlaylistVisible && !_settings.PlaylistDetached && !DockedPlaylistHost.IsMouseOver)
                _fullscreenPlaylistHideTimer.Start();
        };
        _playlistControl.SetDetachedState(_settings.PlaylistDetached);
        _playlistControl.SetContinuousPlay(_settings.AutoPlayNext);
        _playlistControl.ContinuousPlayToggled += enabled => SetContinuousPlay(enabled);
        if (!_settings.PlaylistDetached)
            DockedPlaylistHost.Content = _playlistControl;
    }

    private void ApplySettingsToUi()
    {
        _suppressVolumeEvent = true;
        VolumeSlider.Value = Math.Clamp(_settings.Volume, 0, 100);
        _suppressVolumeEvent = false;

        if (_mediaPlayer is not null)
        {
            _mediaPlayer.Volume = Math.Clamp(_settings.Volume, 0, 100);
            _mediaPlayer.Mute = _settings.IsMuted;
        }

        MuteBtn.Content = _settings.IsMuted ? "🔇" : "🔊";
        MuteMenuItem.IsChecked = _settings.IsMuted;
        AutoFetchSubtitlesMenuItem.IsChecked = _settings.AutoFetchSubtitles;
        SubtitlesBackgroundMenuItem.IsChecked = _settings.SubtitlesBackground;
        ContextSubtitlesBackgroundMenuItem.IsChecked = _settings.SubtitlesBackground;
        RememberPositionMenuItem.IsChecked = _settings.RememberLastPosition;
        ContinuousPlayMenuItem.IsChecked = _settings.AutoPlayNext;
        _playlistControl?.SetContinuousPlay(_settings.AutoPlayNext);
        ApplySkinSelection(_settings.Skin, persist: false);
        UpdateSeekZonesState(_currentFilePath is not null);
        RebuildRecentFilesMenu();
    }

    public void OpenMedia(string filePath, bool skipResumePrompt = false, bool skipRecordFolderHistory = false)
    {
        if (_libVlc is null || _mediaPlayer is null || !File.Exists(filePath))
            return;

        SaveCurrentPlaybackPosition();
        DismissResumePrompt();

        _currentFilePath = filePath;
        _subtitleDelayUs = 0;
        _attachedSubtitlePath = null;
        _pauseAfterNextLoad = false;
        _positionSaveTickCounter = 0;
        VideoOverlayGrid.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(1, 0, 0, 0));
        EmptyStatePanel.Visibility = Visibility.Collapsed;
        SpatialAuraGrid.Opacity = 0;
        HudReticleGrid.BeginAnimation(OpacityProperty, null);
        HudReticleGrid.Opacity = 1;
        _hudReticleHideTimer.Stop();
        _hudReticleHideTimer.Start();
        UpdateSeekZonesState(isPlayingOrLoaded: true);
        EndOfPlaybackBanner.Visibility = Visibility.Collapsed;
        Title = $"{Path.GetFileName(filePath)} — VPVIP";
        WindowTitleText.Text = $"{Path.GetFileName(filePath)} — VPVIP";

        using var media = new Media(_libVlc, filePath, FromType.FromPath);
        _mediaPlayer.Play(media);
        _uiTimer.Start();

        UpdateRecentFiles(filePath);
        var folder = Path.GetDirectoryName(filePath);
        if (!skipRecordFolderHistory && !string.IsNullOrWhiteSpace(folder))
            PlaybackPositionService.RecordFolderFile(_settings, folder, filePath);
        _playlistControl?.HighlightPlayingFile(filePath);
        UpdateAdjacentButtons();
        SetStatus($"Playing: {Path.GetFileName(filePath)}");
        OnMediaOpenedForSubtitles(filePath);

        if (!skipResumePrompt && PlaybackPositionService.ShouldPromptResume(_settings, filePath, out var savedPosMs))
        {
            ShowResumePrompt(filePath, null, savedPosMs, $"Resume from {FormatTime(savedPosMs)}?");
        }
    }

    private void ShowResumePrompt(string filePath, string? folderPath, long posMs, string promptText)
    {
        _pendingResumeFilePath = filePath;
        _pendingResumeFolderPath = folderPath;
        _pendingResumePositionMs = posMs;
        ResumePromptText.Text = promptText;
        ResumePromptBanner.Visibility = Visibility.Visible;
        _resumePromptTimer.Stop();
        _resumePromptTimer.Start();
    }

    partial void OnMediaOpenedForSubtitles(string filePath);

    private void UpdateAdjacentButtons()
    {
        var hasPrev = GetAdjacentTarget(-1) is not null;
        var hasNext = GetAdjacentTarget(+1) is not null;
        PrevFileBtn.IsEnabled = hasPrev;
        NextFileBtn.IsEnabled = hasNext;
    }

    private string? GetAdjacentTarget(int offset)
    {
        if (_playlistControl is not null)
        {
            var plTarget = _playlistControl.GetAdjacentItem(_currentFilePath, offset);
            if (plTarget is not null)
                return plTarget;
        }

        return _currentFilePath is not null
            ? _folderNav.GetAdjacentVideoFile(_currentFilePath, offset)
            : null;
    }

    private void UpdateRecentFiles(string filePath)
    {
        _settings.RecentFiles.RemoveAll(f => string.Equals(f, filePath, StringComparison.OrdinalIgnoreCase));
        _settings.RecentFiles.Insert(0, filePath);
        if (_settings.RecentFiles.Count > 10)
            _settings.RecentFiles.RemoveRange(10, _settings.RecentFiles.Count - 10);
        RebuildRecentFilesMenu();
        _ = _settingsService.SaveAsync(_settings);
    }

    private void RebuildRecentFilesMenu()
    {
        RecentFilesMenu.Items.Clear();
        if (_settings.RecentFiles.Count == 0)
        {
            RecentFilesMenu.Items.Add(new MenuItem { Header = "(Empty)", IsEnabled = false });
            return;
        }

        foreach (var path in _settings.RecentFiles)
        {
            var item = new MenuItem { Header = Path.GetFileName(path), ToolTip = path, Tag = path };
            item.Click += (_, _) => OpenMedia(path);
            RecentFilesMenu.Items.Add(item);
        }
    }

    private void RefreshTrackMenus()
    {
        if (_mediaPlayer is null)
            return;

        AudioTracksMenu.Items.Clear();
        foreach (var track in _mediaPlayer.AudioTrackDescription)
        {
            var item = new MenuItem
            {
                Header = track.Name ?? $"Track {track.Id}",
                IsCheckable = true,
                IsChecked = track.Id == _mediaPlayer.AudioTrack,
                Tag = track.Id
            };
            item.Click += (s, _) =>
            {
                if (s is MenuItem mi && mi.Tag is int id)
                {
                    _mediaPlayer.SetAudioTrack(id);
                    RefreshTrackMenus();
                }
            };
            AudioTracksMenu.Items.Add(item);
        }

        SubtitleTracksMenu.Items.Clear();
        foreach (var track in _mediaPlayer.SpuDescription)
        {
            var item = new MenuItem
            {
                Header = track.Name ?? $"Track {track.Id}",
                IsCheckable = true,
                IsChecked = track.Id == _mediaPlayer.Spu,
                Tag = track.Id
            };
            item.Click += (s, _) =>
            {
                if (s is MenuItem mi && mi.Tag is int id)
                {
                    _mediaPlayer.SetSpu(id);
                    RefreshTrackMenus();
                }
            };
            SubtitleTracksMenu.Items.Add(item);
        }
    }

    private void OnPlaybackEnded()
    {
        _uiTimer.Stop();
        PlayPauseBtn.Content = "▶ Play";

        if (_currentFilePath is not null)
        {
            PlaybackPositionService.RecordPosition(_settings, _currentFilePath, 0, 0);
            _ = _settingsService.SaveAsync(_settings);
        }

        var nextFile = GetAdjacentTarget(+1);
        if (nextFile is not null)
        {
            if (_settings.AutoPlayNext)
            {
                OpenMedia(nextFile);
                return;
            }
            EndOfPlaybackText.Text = $"Finished. Next: {Path.GetFileName(nextFile)}";
            PlayNextEndBtn.Visibility = Visibility.Visible;
        }
        else
        {
            EndOfPlaybackText.Text = "Playback finished.";
            PlayNextEndBtn.Visibility = Visibility.Collapsed;
        }

        EndOfPlaybackBanner.Visibility = Visibility.Visible;
    }

    private void ContinuousPlayToggle_Click(object sender, RoutedEventArgs e) =>
        SetContinuousPlay(ContinuousPlayMenuItem.IsChecked);

    private void SetContinuousPlay(bool enabled)
    {
        _settings.AutoPlayNext = enabled;
        ContinuousPlayMenuItem.IsChecked = enabled;
        _playlistControl?.SetContinuousPlay(enabled);
        _ = _settingsService.SaveAsync(_settings);
        SetStatus(enabled ? "Continuous play: On" : "Continuous play: Off");
    }

    private void UiTimer_Tick(object? sender, EventArgs e)
    {
        if (_mediaPlayer is null)
            return;

        UpdateTimeDisplay();

        PlayPauseBtn.Content = _mediaPlayer.IsPlaying ? "⏸ Pause" : "▶ Play";

        if (_mediaPlayer.IsPlaying && ++_positionSaveTickCounter >= 20)
        {
            _positionSaveTickCounter = 0;
            SaveCurrentPlaybackPosition();
        }
    }

    private void UpdateTimeDisplay()
    {
        if (_mediaPlayer is null)
            return;

        var lengthMs = _mediaPlayer.Length;
        var timeMs = Math.Max(0, _mediaPlayer.Time);
        var primary = PlaybackTimeFormatter.FormatPrimaryTime(timeMs, lengthMs, _settings.ShowRemainingTime);
        var total = PlaybackTimeFormatter.FormatTime(Math.Max(0, lengthMs));
        var ratio = lengthMs > 0 ? Math.Clamp((double)timeMs / lengthMs, 0, 1) : 0;

        ElapsedTimeText.Text = primary;
        TotalTimeText.Text = total;
        if (!_isDraggingSeek)
            SeekSlider.Value = ratio * SeekSlider.Maximum;

        if (UsesFloatingOverlay && _overlayWindow is not null && _overlayWindow.IsVisible)
        {
            _overlayWindow.UpdateState(
                primary, total, ratio, _mediaPlayer.IsPlaying,
                (int)VolumeSlider.Value, _settings.IsMuted, StatusText.Text);
        }
    }

    public void ToggleRemainingTimeDisplay()
    {
        _settings.ShowRemainingTime = !_settings.ShowRemainingTime;
        _ = _settingsService.SaveAsync(_settings);

        if (_mediaPlayer is not null && _mediaPlayer.State != VLCState.Stopped)
            UpdateTimeDisplay();
    }

    private void ElapsedTimeText_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        ToggleRemainingTimeDisplay();
    }

    private static string FormatTime(long ms) => PlaybackTimeFormatter.FormatTime(ms);

    public void TogglePlayPause()
    {
        if (_mediaPlayer is null || _currentFilePath is null)
            return;

        if (_mediaPlayer.State is VLCState.Ended or VLCState.Stopped)
        {
            OpenMedia(_currentFilePath);
            return;
        }

        if (_mediaPlayer.IsPlaying)
        {
            _mediaPlayer.Pause();
            SaveCurrentPlaybackPosition();
        }
        else
        {
            _mediaPlayer.Play();
        }
    }

    private void SaveCurrentPlaybackPosition()
    {
        if (!_settings.RememberLastPosition || _mediaPlayer is null || _currentFilePath is null)
            return;

        var lengthMs = _mediaPlayer.Length;
        var timeMs = _mediaPlayer.Time;
        if (lengthMs <= 0)
            return;

        PlaybackPositionService.RecordPosition(_settings, _currentFilePath, timeMs, lengthMs);
        _ = _settingsService.SaveAsync(_settings);
    }

    private void ResumePosition_Click(object sender, RoutedEventArgs e) => ExecuteResumeLastPosition();
    private void NeverResumeThisFile_Click(object sender, RoutedEventArgs e) => ExecuteNeverResumeThisFile();
    private void NeverResumeAnyFile_Click(object sender, RoutedEventArgs e) => ExecuteNeverResumeAnyFile();
    private void DismissResumePrompt_Click(object sender, RoutedEventArgs e) => DismissResumePrompt();

    private void RememberPositionToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.RememberLastPosition = RememberPositionMenuItem.IsChecked;
        _ = _settingsService.SaveAsync(_settings);
    }

    private void ExecuteResumeLastPosition()
    {
        if (_mediaPlayer is null || _currentFilePath is null)
            return;

        long targetMs = 0;
        var targetFile = _pendingResumeFilePath;
        if (_pendingResumePositionMs.HasValue)
            targetMs = _pendingResumePositionMs.Value;
        else if (PlaybackPositionService.ShouldPromptResume(_settings, _currentFilePath, out var saved))
            targetMs = saved;

        DismissResumePrompt();

        if (!string.IsNullOrWhiteSpace(targetFile) &&
            !string.Equals(targetFile, _currentFilePath, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(targetFile))
        {
            _pendingSeekAfterLoadMs = targetMs > 0 ? targetMs : null;
            OpenMedia(targetFile, skipResumePrompt: true);
            SetStatus($"Resumed {Path.GetFileName(targetFile)} at {FormatTime(targetMs)}");
            return;
        }

        if (targetMs > 0)
        {
            _mediaPlayer.Time = targetMs;
            SetStatus($"Resumed at {FormatTime(targetMs)}");
        }
    }

    private void ExecuteNeverResumeThisFile()
    {
        if (!string.IsNullOrWhiteSpace(_pendingResumeFolderPath))
        {
            PlaybackPositionService.MarkNeverForFolder(_settings, _pendingResumeFolderPath);
            _ = _settingsService.SaveAsync(_settings);
            SetStatus("Won't ask to resume this folder again.");
        }
        else if (_currentFilePath is not null)
        {
            PlaybackPositionService.MarkNeverForFile(_settings, _currentFilePath);
            _ = _settingsService.SaveAsync(_settings);
            SetStatus("Won't ask to resume this file again.");
        }
        DismissResumePrompt();
    }

    private void ExecuteNeverResumeAnyFile()
    {
        PlaybackPositionService.DisableResumePrompts(_settings);
        RememberPositionMenuItem.IsChecked = false;
        _ = _settingsService.SaveAsync(_settings);
        SetStatus("Disabled resume last position prompts.");
        DismissResumePrompt();
    }

    private void DismissResumePrompt()
    {
        _resumePromptTimer.Stop();
        _pendingResumePositionMs = null;
        _pendingResumeFilePath = null;
        _pendingResumeFolderPath = null;
        if (ResumePromptBanner is not null)
            ResumePromptBanner.Visibility = Visibility.Collapsed;
    }

    public void SeekRelativeSeconds(int direction)
    {
        if (_mediaPlayer is null || _mediaPlayer.Length <= 0)
            return;

        var deltaMs = direction * Math.Max(1, _settings.SeekStepSeconds) * 1000L;
        var target = Math.Clamp(_mediaPlayer.Time + deltaMs, 0, _mediaPlayer.Length);
        _mediaPlayer.Time = target;
        SetStatus(direction < 0 ? $"Rewind {_settings.SeekStepSeconds}s" : $"Forward {_settings.SeekStepSeconds}s");
    }

    public void SeekToRatio(double ratio)
    {
        if (_mediaPlayer is null || _mediaPlayer.Length <= 0)
            return;
        _mediaPlayer.Time = (long)(Math.Clamp(ratio, 0, 1) * _mediaPlayer.Length);
    }

    public void SetVolume(int volume)
    {
        var clamped = Math.Clamp(volume, 0, 100);
        _settings.Volume = clamped;
        if (_mediaPlayer is not null)
            _mediaPlayer.Volume = clamped;

        _suppressVolumeEvent = true;
        VolumeSlider.Value = clamped;
        _suppressVolumeEvent = false;

        SetStatus($"Volume: {clamped}%");
        ShowOsd($"Volume: {clamped}%");
        _ = _settingsService.SaveAsync(_settings);
    }

    public void AdjustVolumeByWheel(int delta) => SetVolume(_settings.Volume + (delta > 0 ? 5 : -5));

    private void ShowOsd(string text)
    {
        if (OsdText is null || OsdBanner is null || _osdTimer is null)
            return;
        OsdText.Text = text;
        OsdBanner.Visibility = Visibility.Visible;
        _osdTimer.Stop();
        _osdTimer.Start();
    }

    public void ToggleMute()
    {
        bool nextMuted = !_settings.IsMuted;
        _settings.IsMuted = nextMuted;
        if (_mediaPlayer is not null)
            _mediaPlayer.Mute = nextMuted;
        MuteBtn.Content = nextMuted ? "🔇" : "🔊";
        MuteMenuItem.IsChecked = nextMuted;
        SetStatus(nextMuted ? "Muted" : $"Volume: {_settings.Volume}%");
        _ = _settingsService.SaveAsync(_settings);
    }

    public void PlayNextInFolder()
    {
        var next = GetAdjacentTarget(+1);
        if (next is not null)
            OpenMedia(next);
        else
            SetStatus("No next video.");
    }

    public void PlayPreviousInFolder()
    {
        var prev = GetAdjacentTarget(-1);
        if (prev is not null)
            OpenMedia(prev);
        else
            SetStatus("No previous video.");
    }

    public void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _pointerTracker.Cancel();
            _pendingPointerTarget = PointerClickTarget.None;
            _savedWindowState = WindowState;
            _savedWindowStyle = WindowStyle;
            _savedResizeMode = ResizeMode;

            TopMenuBar.Visibility = Visibility.Collapsed;
            BottomControlBar.Visibility = Visibility.Collapsed;
            WindowFrameBorder.BorderThickness = new Thickness(0);
            if (!_isPlaylistPinned)
                HideDockedPlaylistUi();
            _isFullscreen = true;
            FullscreenMenuItem.IsChecked = true;
            RootGrid.Margin = new Thickness(0);
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, null);
            if (WindowState == WindowState.Maximized)
                WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            UpdateMaximizedChromeMargin();

            _overlayWindow ??= new FullscreenOverlayWindow(this) { Owner = this };
            _overlayWindow.UpdateViewState(CurrentViewMode, true);
            PositionOverlay();
            _overlayWindow.ShowAnimated();
            _overlayHideTimer.Start();
        }
        else
        {
            _overlayHideTimer.Stop();
            _fullscreenPlaylistHideTimer.Stop();
            _overlayWindow?.Hide();
            SetVideoCursorHidden(false);

            WindowStyle = _savedWindowStyle;
            ResizeMode = _savedResizeMode;
            WindowState = _savedWindowState;
            _isFullscreen = false;
            FullscreenMenuItem.IsChecked = false;
            SetViewMode(CurrentViewMode);
            UpdateMaximizedChromeMargin();
        }
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        UpdateMaximizedChromeMargin();
        if (MaxRestoreBtn is not null)
            MaxRestoreBtn.Content = WindowState == WindowState.Maximized ? "❐" : "□";
    }

    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        if (CurrentViewMode == WindowViewMode.VideoFrame && !_isFullscreen)
            PositionOverlay();
    }

    private void Window_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (CurrentViewMode == WindowViewMode.VideoFrame && !_isFullscreen)
            PositionOverlay();
    }

    private void UpdateMaximizedChromeMargin()
    {
        if (RootGrid is null)
            return;
        RootGrid.Margin = WindowState == WindowState.Maximized && !_isFullscreen
            ? new Thickness(7)
            : new Thickness(0);
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeRestore_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void PositionOverlay()
    {
        if (_overlayWindow is null || !IsLoaded)
            return;

        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null && VideoView.ActualWidth > 0 && VideoView.ActualHeight > 0)
        {
            var topLeftScreen = VideoView.PointToScreen(new Point(0, 0));
            var bottomRightScreen = VideoView.PointToScreen(new Point(VideoView.ActualWidth, VideoView.ActualHeight));
            var transform = source.CompositionTarget.TransformFromDevice;
            var topLeft = transform.Transform(topLeftScreen);
            var bottomRight = transform.Transform(bottomRightScreen);

            _overlayWindow.Left = topLeft.X;
            _overlayWindow.Width = Math.Max(300, bottomRight.X - topLeft.X);
            _overlayWindow.Top = bottomRight.Y - _overlayWindow.Height;
        }
        else
        {
            _overlayWindow.Left = Left;
            _overlayWindow.Width = ActualWidth;
            _overlayWindow.Top = Top + ActualHeight - _overlayWindow.Height;
        }
    }

    public void SetStatus(string message)
    {
        if (StatusText is not null)
            StatusText.Text = message;
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Open Video or Playlist",
            Filter = "Video & Playlist Files|*.mkv;*.mp4;*.avi;*.mov;*.wmv;*.webm;*.flv;*.m4v;*.ts;*.mpg;*.mpeg;*.vip|Very Important Playlist (*.vip)|*.vip|All Files|*.*"
        };
        if (dlg.ShowDialog(this) == true)
        {
            if (string.Equals(Path.GetExtension(dlg.FileName), ".vip", StringComparison.OrdinalIgnoreCase))
                _ = OpenVipPlaylistAsync(dlg.FileName);
            else
                OpenMedia(dlg.FileName);
        }
    }

    private async Task OpenVipPlaylistAsync(string vipPath)
    {
        if (_playlistControl is null)
            return;
        ShowPlaylist();
        await _playlistControl.LoadVipFileAsync(vipPath, playFirst: true);
        SetStatus($"Loaded playlist: {Path.GetFileName(vipPath)}");
    }

    private void OpenPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (_playlistControl is null)
            return;
        ShowPlaylist();
        _ = _playlistControl.PromptOpenVipAsync(this);
    }

    private void SavePlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (_playlistControl is not null)
            _ = _playlistControl.PromptSaveVipAsync(this);
    }

    private void TogglePlaylist_Click(object sender, RoutedEventArgs e) => TogglePlaylist();
    private void DetachPlaylist_Click(object sender, RoutedEventArgs e) => TogglePlaylistDetached();

    public void TogglePlaylist()
    {
        if (_isPlaylistVisible)
            HidePlaylist();
        else
            ShowPlaylist();
    }

    private void ShowPlaylist()
    {
        if (_playlistControl is null)
            return;

        _isPlaylistVisible = true;
        PlaylistMenuItem.IsChecked = true;
        _playlistControl.SetDetachedState(_settings.PlaylistDetached);

        if (_settings.PlaylistDetached)
        {
            HideDockedPlaylistUi();
            DockedPlaylistHost.Content = null;
            if (_playlistWindow is null)
            {
                _playlistWindow = new PlaylistWindow(_playlistControl) { Owner = this };
                _playlistWindow.UserHidden += () =>
                {
                    _isPlaylistVisible = false;
                    PlaylistMenuItem.IsChecked = false;
                };
            }
            else
            {
                _playlistWindow.AttachContent(_playlistControl);
            }
            _playlistWindow.Show();
            _playlistWindow.Activate();
        }
        else
        {
            _playlistWindow?.DetachContent();
            _playlistWindow?.Hide();
            DockedPlaylistHost.Content = _playlistControl;
            if (!_isFullscreen || _isPlaylistPinned)
                ShowDockedPlaylistUi();
        }
    }

    private void ShowDockedPlaylistUi()
    {
        PlaylistColumn.Width = new GridLength(300);
        PlaylistSplitter.Visibility = Visibility.Visible;
        DockedPlaylistHost.Visibility = Visibility.Visible;
    }

    private void PlaylistHoverStrip_MouseEnter(object sender, MouseEventArgs e)
    {
        if (_isPlaylistVisible && !_settings.PlaylistDetached)
        {
            _fullscreenPlaylistHideTimer.Stop();
            ShowDockedPlaylistUi();
        }
    }

    private void DockedPlaylistHost_MouseLeave(object sender, MouseEventArgs e)
    {
        if (_isPlaylistVisible && !_isPlaylistPinned && !_settings.PlaylistDetached)
        {
            _fullscreenPlaylistHideTimer.Stop();
            _fullscreenPlaylistHideTimer.Start();
        }
    }

    private void HidePlaylist()
    {
        _isPlaylistVisible = false;
        PlaylistMenuItem.IsChecked = false;
        HideDockedPlaylistUi();
        _playlistWindow?.Hide();
    }

    private void HideDockedPlaylistUi()
    {
        PlaylistColumn.Width = new GridLength(0);
        PlaylistSplitter.Visibility = Visibility.Collapsed;
        DockedPlaylistHost.Visibility = Visibility.Collapsed;
    }

    public void TogglePlaylistDetached()
    {
        _settings.PlaylistDetached = !_settings.PlaylistDetached;
        _ = _settingsService.SaveAsync(_settings);
        if (_isPlaylistVisible)
            ShowPlaylist();
        else
            _playlistControl?.SetDetachedState(_settings.PlaylistDetached);
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Select Video Folder" };
        if (dlg.ShowDialog(this) != true)
            return;

        var videos = PlaylistService.CollectVideosFromFolder(dlg.FolderName)
            .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (videos.Count > 0)
        {
            bool shouldPromptFolder = PlaybackPositionService.ShouldPromptFolderResume(
                _settings, dlg.FolderName, videos, out var resumeFile, out var savedPosMs);

            if (_playlistControl is not null)
            {
                _playlistControl.Items.Clear();
                _playlistControl.AddFiles(videos);
                if (_settings.PlaylistDetached)
                    _settings.PlaylistDetached = false;
                ShowPlaylist();
            }
            OpenMedia(videos[0], skipResumePrompt: shouldPromptFolder, skipRecordFolderHistory: shouldPromptFolder);

            if (shouldPromptFolder && resumeFile is not null)
            {
                ShowResumePrompt(
                    resumeFile,
                    dlg.FolderName,
                    savedPosMs,
                    $"Resume {Path.GetFileName(resumeFile)} at {FormatTime(savedPosMs)}?");
            }
        }
        else
        {
            SetStatus("No supported video files found in folder.");
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
    private void CopyTimestamp_Click(object sender, RoutedEventArgs e)
    {
        if (_mediaPlayer is not null)
            Clipboard.SetText(FormatTime(Math.Max(0, _mediaPlayer.Time)));
    }

    private void Fullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();
    private void AlwaysOnTop_Click(object sender, RoutedEventArgs e) => Topmost = AlwaysOnTopMenuItem.IsChecked;
    public void SetViewMode(WindowViewMode mode)
    {
        _pointerTracker.Cancel();
        _pendingPointerTarget = PointerClickTarget.None;
        CurrentViewMode = mode;
        MinimalModeMenuItem.IsChecked = mode == WindowViewMode.Minimal;
        VideoFrameMenuItem.IsChecked = mode == WindowViewMode.VideoFrame;
        ContextVideoFrameMenuItem.IsChecked = mode == WindowViewMode.VideoFrame;

        _minimalMenuHideTimer.Stop();
        _fullscreenPlaylistHideTimer.Stop();

        if (_isFullscreen)
        {
            _overlayWindow?.UpdateViewState(mode, true);
            return;
        }

        TopMenuBar.Visibility = mode == WindowViewMode.Normal ? Visibility.Visible : Visibility.Collapsed;
        BottomControlBar.Visibility = mode == WindowViewMode.VideoFrame ? Visibility.Collapsed : Visibility.Visible;
        WindowFrameBorder.BorderThickness = mode == WindowViewMode.VideoFrame ? new Thickness(1) : new Thickness(0);

        System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome
        {
            CaptionHeight = mode == WindowViewMode.VideoFrame ? 0 : 32,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0)
        });

        if (mode == WindowViewMode.VideoFrame)
        {
            if (!_isPlaylistPinned)
                HideDockedPlaylistUi();

            _overlayWindow ??= new FullscreenOverlayWindow(this) { Owner = this };
            _overlayWindow.UpdateViewState(mode, false);
            PositionOverlay();
            _overlayWindow.ShowAnimated();
            _overlayHideTimer.Stop();
            _overlayHideTimer.Start();
            SetStatus("Video frame: drag video to move, move mouse for controls");
        }
        else
        {
            _overlayHideTimer.Stop();
            _overlayWindow?.Hide();
            SetVideoCursorHidden(false);
            if (_isPlaylistVisible && !_settings.PlaylistDetached)
                ShowDockedPlaylistUi();
            if (mode == WindowViewMode.Minimal)
                SetStatus("Minimal mode: hover top edge or press Alt for menu");
        }
    }

    public void SelectViewFromOverlay(WindowViewMode mode)
    {
        CurrentViewMode = mode;
        if (_isFullscreen)
            ToggleFullscreen();
        else
            SetViewMode(mode);
    }

    private void MinimalMode_Click(object sender, RoutedEventArgs e) =>
        SetViewMode(CurrentViewMode == WindowViewMode.Minimal ? WindowViewMode.Normal : WindowViewMode.Minimal);

    private void ContextMinimalMode_Click(object sender, RoutedEventArgs e) =>
        SetViewMode(CurrentViewMode == WindowViewMode.Minimal ? WindowViewMode.Normal : WindowViewMode.Minimal);

    private void VideoFrame_Click(object sender, RoutedEventArgs e) =>
        SetViewMode(CurrentViewMode == WindowViewMode.VideoFrame ? WindowViewMode.Normal : WindowViewMode.VideoFrame);

    private void ContextVideoFrame_Click(object sender, RoutedEventArgs e) =>
        SetViewMode(CurrentViewMode == WindowViewMode.VideoFrame ? WindowViewMode.Normal : WindowViewMode.VideoFrame);

    private void TopMenuHoverZone_MouseEnter(object sender, MouseEventArgs e)
    {
        if (CurrentViewMode == WindowViewMode.Minimal && !_isFullscreen)
        {
            TopMenuBar.Visibility = Visibility.Visible;
            _minimalMenuHideTimer.Stop();
            _fullscreenPlaylistHideTimer.Stop();
            _minimalMenuHideTimer.Start();
        }
    }

    private void TopMenuBar_MouseLeave(object sender, MouseEventArgs e)
    {
        if (CurrentViewMode == WindowViewMode.Minimal && !_isFullscreen)
        {
            _minimalMenuHideTimer.Stop();
            _fullscreenPlaylistHideTimer.Stop();
            _minimalMenuHideTimer.Start();
        }
    }

    private void AspectRatio_Click(object sender, RoutedEventArgs e)
    {
        if (_mediaPlayer is null || sender is not MenuItem mi)
            return;

        _selectedAspectRatioTag = mi.Tag?.ToString();
        ApplyAspectRatio();
    }

    private void ApplyAspectRatio()
    {
        if (_mediaPlayer is null)
            return;

        if (string.Equals(_selectedAspectRatioTag, "FILL", StringComparison.OrdinalIgnoreCase))
        {
            if (VideoView.ActualWidth > 0 && VideoView.ActualHeight > 0)
                _mediaPlayer.AspectRatio = $"{(int)VideoView.ActualWidth}:{(int)VideoView.ActualHeight}";
        }
        else
        {
            _mediaPlayer.AspectRatio = string.IsNullOrEmpty(_selectedAspectRatioTag) ? null : _selectedAspectRatioTag;
        }
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e) => TogglePlayPause();
    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrentPlaybackPosition();
        DismissResumePrompt();
        CancelPendingSubtitles();
        _mediaPlayer?.Stop();
        _uiTimer.Stop();
        PlayPauseBtn.Content = "▶ Play";
        ElapsedTimeText.Text = "00:00:00";
        TotalTimeText.Text = "00:00:00";
        SeekSlider.Value = 0;
        _hudReticleHideTimer.Stop();
        HudReticleGrid.BeginAnimation(OpacityProperty, null);
        HudReticleGrid.Opacity = 1;
        SpatialAuraGrid.Opacity = 1;
        VideoOverlayGrid.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, "BgPrimary");
        EmptyStatePanel.Visibility = Visibility.Visible;
        UpdateSeekZonesState(isPlayingOrLoaded: false);
        EndOfPlaybackBanner.Visibility = Visibility.Collapsed;
        SetStatus("Stopped");
    }

    private void Rewind_Click(object sender, RoutedEventArgs e) => SeekRelativeSeconds(-1);
    private void Forward_Click(object sender, RoutedEventArgs e) => SeekRelativeSeconds(+1);
    private void PrevFile_Click(object sender, RoutedEventArgs e) => PlayPreviousInFolder();
    private void NextFile_Click(object sender, RoutedEventArgs e) => PlayNextInFolder();
    private void Mute_Click(object sender, RoutedEventArgs e) => ToggleMute();
    private void VolumeUp_Click(object sender, RoutedEventArgs e) => SetVolume(_settings.Volume + 5);
    private void VolumeDown_Click(object sender, RoutedEventArgs e) => SetVolume(_settings.Volume - 5);

    private void SkinMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is string skinId)
            ApplySkinSelection(skinId, persist: true);
    }

    private void ApplySkinSelection(string? skinId, bool persist)
    {
        var skin = SkinService.ApplySkin(Application.Current, skinId);
        _settings.Skin = skin.Id;

        SkinSpatialMenuItem.IsChecked = skin.Id == "obsidian-spatial";
        SkinEditorialMenuItem.IsChecked = skin.Id == "aether-editorial";
        SkinHudMenuItem.IsChecked = skin.Id == "kinetic-hud";

        ContextSkinSpatialMenuItem.IsChecked = SkinSpatialMenuItem.IsChecked;
        ContextSkinEditorialMenuItem.IsChecked = SkinEditorialMenuItem.IsChecked;
        ContextSkinHudMenuItem.IsChecked = SkinHudMenuItem.IsChecked;

        if (_currentFilePath is null)
            VideoOverlayGrid.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, "BgPrimary");

        Dispatcher.BeginInvoke(UpdateBottomBarAdaptiveLabels, DispatcherPriority.Loaded);

        if (persist)
        {
            SetStatus($"Skin: {skin.DisplayName}");
            ShowOsd($"Skin: {skin.DisplayName}");
            _ = _settingsService.SaveAsync(_settings);
        }
    }

    private void BottomControlBar_SizeChanged(object sender, SizeChangedEventArgs e) =>
        UpdateBottomBarAdaptiveLabels();

    private void UpdateBottomBarAdaptiveLabels()
    {
        if (BottomControlBar is null || CenterTransportPanel is null || RightControlsPanel is null)
            return;
        if (BottomControlBar.ActualWidth <= 0 || CenterTransportPanel.ActualWidth <= 0)
            return;

        double availableForRight = (BottomControlBar.ActualWidth
            - BottomControlBar.Padding.Left
            - BottomControlBar.Padding.Right
            - CenterTransportPanel.ActualWidth) / 2.0 - 12;

        SetUtilityLabelsVisibility(Visibility.Visible);
        RightControlsPanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        if (RightControlsPanel.DesiredSize.Width > availableForRight)
            SetUtilityLabelsVisibility(Visibility.Collapsed);
    }

    private void SetUtilityLabelsVisibility(Visibility visibility)
    {
        PlaylistBtnLabel.Visibility = visibility;
        SubtitlesBtnLabel.Visibility = visibility;
        ViewBtnLabel.Visibility = visibility;
    }

    private void BottomViewBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = BottomViewBtn,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Top
        };

        foreach (var (label, mode) in new[]
        {
            ("Normal", WindowViewMode.Normal),
            ("Minimal Mode", WindowViewMode.Minimal),
            ("Video Frame", WindowViewMode.VideoFrame)
        })
        {
            var item = new MenuItem
            {
                Header = label,
                IsCheckable = true,
                IsChecked = CurrentViewMode == mode
            };
            var targetMode = mode;
            item.Click += (_, _) => SetViewMode(targetMode);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    private void Speed_Click(object sender, RoutedEventArgs e)
    {
        if (_mediaPlayer is not null && sender is MenuItem mi && float.TryParse(mi.Tag?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var rate))
        {
            _mediaPlayer.SetRate(rate);
            SetStatus($"Speed: {rate}x");
        }
    }

    private void LoadSubtitleFile_Click(object sender, RoutedEventArgs e)
    {
        if (_mediaPlayer is null || _currentFilePath is null)
            return;

        var dlg = new OpenFileDialog
        {
            Title = "Load Subtitle File",
            Filter = "Subtitle Files|*.srt;*.ass;*.ssa;*.vtt;*.sub|All Files|*.*"
        };
        if (dlg.ShowDialog(this) == true)
            AttachSubtitleFile(dlg.FileName);
    }

    public void AttachSubtitleFile(string subtitlePath)
    {
        if (_mediaPlayer is null || _currentFilePath is null || !File.Exists(subtitlePath))
            return;

        _attachedSubtitlePath = subtitlePath;
        _mediaPlayer.AddSlave(MediaSlaveType.Subtitle, new Uri(subtitlePath).AbsoluteUri, true);
        SetStatus($"Subtitles loaded: {Path.GetFileName(subtitlePath)}");
        Dispatcher.BeginInvoke(RefreshTrackMenus);
    }

    private void AutoFetchToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.AutoFetchSubtitles = AutoFetchSubtitlesMenuItem.IsChecked;
        _ = _settingsService.SaveAsync(_settings);
    }

    private void SubtitlesBackgroundToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.SubtitlesBackground = !_settings.SubtitlesBackground;
        SubtitlesBackgroundMenuItem.IsChecked = _settings.SubtitlesBackground;
        ContextSubtitlesBackgroundMenuItem.IsChecked = _settings.SubtitlesBackground;
        _ = _settingsService.SaveAsync(_settings);
        RebuildLibVlcForSettings();
        SetStatus(_settings.SubtitlesBackground ? "Subtitles background: On" : "Subtitles background: Off");
    }

    private void InitializeLibVlcPlayer()
    {
        _libVlc = new LibVLC(LibVlcOptionsBuilder.Build(_settings));
        _mediaPlayer = new LibVLCSharp.Shared.MediaPlayer(_libVlc)
        {
            EnableMouseInput = false,
            EnableKeyInput = false
        };
        VideoView.MediaPlayer = _mediaPlayer;

        _mediaPlayer.EndReached += (_, _) => Dispatcher.BeginInvoke(OnPlaybackEnded);
        _mediaPlayer.Playing += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (_mediaPlayer is not null)
            {
                _mediaPlayer.Volume = Math.Clamp(_settings.Volume, 0, 100);
                _mediaPlayer.Mute = _settings.IsMuted;
                if (_subtitleDelayUs != 0)
                    _mediaPlayer.SetSpuDelay(_subtitleDelayUs);
                ApplyAspectRatio();
            }
            if (_pendingSeekAfterLoadMs.HasValue && _mediaPlayer is not null)
            {
                _mediaPlayer.Time = _pendingSeekAfterLoadMs.Value;
                _pendingSeekAfterLoadMs = null;
            }
            if (_pauseAfterNextLoad && _mediaPlayer is not null)
            {
                _pauseAfterNextLoad = false;
                _mediaPlayer.SetPause(true);
            }
            RefreshTrackMenus();
        });
    }

    private void RebuildLibVlcForSettings()
    {
        var currentFile = _currentFilePath;
        var hasLoadedMedia = !string.IsNullOrWhiteSpace(currentFile) && File.Exists(currentFile);
        var currentTimeMs = _mediaPlayer?.Time ?? -1;
        var wasPlaying = _mediaPlayer?.IsPlaying == true;
        var wasPaused = hasLoadedMedia && !wasPlaying && currentTimeMs >= 0;
        var attachedSub = _attachedSubtitlePath;

        VideoView.MediaPlayer = null;
        _mediaPlayer?.Stop();
        _mediaPlayer?.Dispose();
        _mediaPlayer = null;
        _libVlc?.Dispose();
        _libVlc = null;

        InitializeLibVlcPlayer();

        if (!hasLoadedMedia || _libVlc is null || _mediaPlayer is null)
            return;

        _pendingSeekAfterLoadMs = currentTimeMs > 0 ? currentTimeMs : null;
        _pauseAfterNextLoad = wasPaused;
        using var media = new Media(_libVlc, currentFile!, FromType.FromPath);
        _mediaPlayer.Play(media);

        if (!string.IsNullOrWhiteSpace(attachedSub) && File.Exists(attachedSub))
            _mediaPlayer.AddSlave(MediaSlaveType.Subtitle, new Uri(attachedSub).AbsoluteUri, true);
    }

    private void SubtitleDelay_Click(object sender, RoutedEventArgs e)
    {
        if (_mediaPlayer is null || sender is not MenuItem mi || !long.TryParse(mi.Tag?.ToString(), out var deltaMs))
            return;

        _subtitleDelayUs = deltaMs == 0 ? 0 : _subtitleDelayUs + (deltaMs * 1000);
        _mediaPlayer.SetSpuDelay(_subtitleDelayUs);
        SetStatus($"Subtitle delay: {_subtitleDelayUs / 1000} ms");
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new AboutWindow { Owner = this };
        dlg.ShowDialog();
    }

    private void DismissEndBanner_Click(object sender, RoutedEventArgs e) => EndOfPlaybackBanner.Visibility = Visibility.Collapsed;

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_suppressVolumeEvent && IsLoaded)
            SetVolume((int)Math.Round(e.NewValue));
    }

    private void SeekSlider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) => _isDraggingSeek = true;

    private void SeekSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isDraggingSeek = false;
        if (SeekSlider.Maximum > 0)
            SeekToRatio(SeekSlider.Value / SeekSlider.Maximum);
    }

    private void SeekSlider_LostMouseCapture(object sender, MouseEventArgs e) => _isDraggingSeek = false;

    private void VideoSurface_MouseWheel(object sender, MouseWheelEventArgs e) => AdjustVolumeByWheel(e.Delta);

    private void VideoSurface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            _pointerTracker.Cancel();
            _pendingPointerTarget = PointerClickTarget.None;
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        if (!_isFullscreen)
        {
            BeginVideoPointerPress(sender, e, PointerClickTarget.Surface);
            return;
        }

        FocusVideoSurface(sender);
    }

    private void FocusVideoSurface(object sender)
    {
        Activate();
        Focus();
        if (sender is IInputElement el)
            Keyboard.Focus(el);
    }

    private void BeginVideoPointerPress(object sender, MouseButtonEventArgs e, PointerClickTarget target)
    {
        _pendingPointerTarget = target;
        _pointerTracker.BeginPress(e.GetPosition(this));
        if (sender is IInputElement el)
            el.CaptureMouse();
        e.Handled = true;
    }

    private void VideoPointer_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed &&
            !_isFullscreen &&
            _pointerTracker.ShouldStartDrag(e.GetPosition(this)))
        {
            if (sender is IInputElement el && el.IsMouseCaptured)
                el.ReleaseMouseCapture();
            _pendingPointerTarget = PointerClickTarget.None;
            DragMove();
            return;
        }

        Window_MouseMove(sender, e);
    }

    private void VideoPointer_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var target = _pendingPointerTarget;
        _pendingPointerTarget = PointerClickTarget.None;

        bool shouldClick = VideoPointerGestureTracker.CompleteClickAndRelease(
            _pointerTracker,
            () =>
            {
                if (sender is IInputElement el && el.IsMouseCaptured)
                    el.ReleaseMouseCapture();
            });

        if (!shouldClick || _isFullscreen)
            return;

        switch (target)
        {
            case PointerClickTarget.Surface:
                FocusVideoSurface(sender);
                break;
            case PointerClickTarget.LeftSeek:
                SeekRelativeSeconds(-1);
                Activate();
                Focus();
                break;
            case PointerClickTarget.RightSeek:
                SeekRelativeSeconds(+1);
                Activate();
                Focus();
                break;
        }
        e.Handled = true;
    }

    private void VideoPointer_LostMouseCapture(object sender, MouseEventArgs e)
    {
        _pointerTracker.Cancel();
        _pendingPointerTarget = PointerClickTarget.None;
    }

    private void VideoOverlay_PreviewKeyDown(object sender, KeyEventArgs e) => HandleShortcutKey(e);

    private void UpdateSeekZonesState(bool isPlayingOrLoaded)
    {
        var vis = isPlayingOrLoaded ? Visibility.Visible : Visibility.Collapsed;
        LeftSeekZone.Visibility = vis;
        RightSeekZone.Visibility = vis;
        LeftSeekZoneText.Text = $"< {_settings.SeekStepSeconds} secs";
        RightSeekZoneText.Text = $"> {_settings.SeekStepSeconds} secs";
    }

    private void SetVideoCursorHidden(bool hidden)
    {
        if (VideoOverlayGrid is not null)
            VideoOverlayGrid.Cursor = hidden ? Cursors.None : null;
        if (LeftSeekZone is not null)
        {
            LeftSeekZone.Cursor = hidden ? Cursors.None : Cursors.Hand;
            if (hidden)
                AnimateSeekZoneOpacity(LeftSeekZone, 0);
            else if (LeftSeekZone.IsMouseOver)
                AnimateSeekZoneOpacity(LeftSeekZone, 1);
        }
        if (RightSeekZone is not null)
        {
            RightSeekZone.Cursor = hidden ? Cursors.None : Cursors.Hand;
            if (hidden)
                AnimateSeekZoneOpacity(RightSeekZone, 0);
            else if (RightSeekZone.IsMouseOver)
                AnimateSeekZoneOpacity(RightSeekZone, 1);
        }
    }

    private static void AnimateSeekZoneOpacity(UIElement el, double targetOpacity)
    {
        var anim = new System.Windows.Media.Animation.DoubleAnimation(targetOpacity, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase
            {
                EasingMode = targetOpacity > 0
                    ? System.Windows.Media.Animation.EasingMode.EaseIn
                    : System.Windows.Media.Animation.EasingMode.EaseOut
            }
        };
        el.BeginAnimation(OpacityProperty, anim);
    }

    private void VideoOverlayGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        double rawWidth = e.NewSize.Width * 0.16;
        int rounded = (int)Math.Clamp(Math.Round(rawWidth / 10.0) * 10, 110, 280);
        LeftSeekZone.Width = rounded;
        RightSeekZone.Width = rounded;
        if (string.Equals(_selectedAspectRatioTag, "FILL", StringComparison.OrdinalIgnoreCase))
            ApplyAspectRatio();
    }

    private void SeekZone_MouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el)
            AnimateSeekZoneOpacity(el, 1);
    }

    private void SeekZone_MouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el)
            AnimateSeekZoneOpacity(el, 0);
    }

    private void LeftSeekZone_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            _pointerTracker.Cancel();
            _pendingPointerTarget = PointerClickTarget.None;
            ToggleFullscreen();
        }
        else if (!_isFullscreen)
        {
            BeginVideoPointerPress(sender, e, PointerClickTarget.LeftSeek);
            return;
        }
        else
        {
            SeekRelativeSeconds(-1);
            Activate();
            Focus();
        }
        e.Handled = true;
    }

    private void RightSeekZone_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            _pointerTracker.Cancel();
            _pendingPointerTarget = PointerClickTarget.None;
            ToggleFullscreen();
        }
        else if (!_isFullscreen)
        {
            BeginVideoPointerPress(sender, e, PointerClickTarget.RightSeek);
            return;
        }
        else
        {
            SeekRelativeSeconds(+1);
            Activate();
            Focus();
        }
        e.Handled = true;
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        if (UsesFloatingOverlay && _overlayWindow is not null)
        {
            PositionOverlay();
            if (_isFullscreen)
                SetVideoCursorHidden(false);
            if (!_overlayWindow.IsVisible || _overlayWindow.RootBorder.Opacity < 0.99)
                _overlayWindow.ShowAnimated();
            _overlayHideTimer.Stop();
            _overlayHideTimer.Start();
        }
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
            return;

        var first = files[0];
        var ext = Path.GetExtension(first);
        if (LocalSubtitleFinder.SupportedSubtitleExtensions.Contains(ext))
            AttachSubtitleFile(first);
        else if (string.Equals(ext, ".vip", StringComparison.OrdinalIgnoreCase))
            _ = OpenVipPlaylistAsync(first);
        else if (FolderNavigationService.SupportedVideoExtensions.Contains(ext))
            OpenMedia(first);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e) => HandleShortcutKey(e);

    public void HandleShortcutKey(KeyEventArgs e)
    {
        var focused = Keyboard.FocusedElement;
        if (focused is TextBox || focused is MenuItem)
            return;

        if (e.Key == Key.Escape && _isFullscreen)
        {
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        if (CurrentViewMode == WindowViewMode.Minimal && !_isFullscreen &&
            (e.Key is Key.LeftAlt or Key.RightAlt || (e.Key == Key.System && e.SystemKey is Key.LeftAlt or Key.RightAlt)))
        {
            if (TopMenuBar.Visibility != Visibility.Visible)
            {
                TopMenuBar.Visibility = Visibility.Visible;
                _minimalMenuHideTimer.Stop();
        _fullscreenPlaylistHideTimer.Stop();
                _minimalMenuHideTimer.Start();
            }
            else
            {
                TopMenuBar.Visibility = Visibility.Collapsed;
                _minimalMenuHideTimer.Stop();
        _fullscreenPlaylistHideTimer.Stop();
                e.Handled = true;
            }
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var actionId = ShortcutService.FindMatchingAction(key, Keyboard.Modifiers, _settings.Shortcuts);
        if (actionId is null)
            return;

        if (key == Key.Space && focused is Button)
            return;

        e.Handled = true;
        switch (actionId)
        {
            case ShortcutIds.OpenFile: OpenFile_Click(this, e); break;
            case ShortcutIds.OpenFolder: OpenFolder_Click(this, e); break;
            case ShortcutIds.OpenPlaylist: OpenPlaylist_Click(this, e); break;
            case ShortcutIds.SavePlaylist: SavePlaylist_Click(this, e); break;
            case ShortcutIds.Exit: Close(); break;
            case ShortcutIds.Preferences: OnPreferencesRequested(); break;
            case ShortcutIds.CopyTimestamp: CopyTimestamp_Click(this, e); break;
            case ShortcutIds.Fullscreen: ToggleFullscreen(); break;
            case ShortcutIds.TogglePlaylist: TogglePlaylist(); break;
            case ShortcutIds.DetachPlaylist: TogglePlaylistDetached(); break;
            case ShortcutIds.AlwaysOnTop:
                AlwaysOnTopMenuItem.IsChecked = !AlwaysOnTopMenuItem.IsChecked;
                AlwaysOnTop_Click(this, e);
                break;
            case ShortcutIds.MinimalMode:
                SetViewMode(CurrentViewMode == WindowViewMode.Minimal ? WindowViewMode.Normal : WindowViewMode.Minimal);
                break;
            case ShortcutIds.VideoFrame:
                SetViewMode(CurrentViewMode == WindowViewMode.VideoFrame ? WindowViewMode.Normal : WindowViewMode.VideoFrame);
                break;
            case ShortcutIds.PlayPause: TogglePlayPause(); break;
            case ShortcutIds.Stop: Stop_Click(this, e); break;
            case ShortcutIds.Rewind: SeekRelativeSeconds(-1); break;
            case ShortcutIds.Forward: SeekRelativeSeconds(+1); break;
            case ShortcutIds.PreviousFile: PlayPreviousInFolder(); break;
            case ShortcutIds.NextFile: PlayNextInFolder(); break;
            case ShortcutIds.SpeedSlower: SetPlaybackRate(0.5f); break;
            case ShortcutIds.SpeedNormal: SetPlaybackRate(1.0f); break;
            case ShortcutIds.SpeedFaster: SetPlaybackRate(1.5f); break;
            case ShortcutIds.Speed2x: SetPlaybackRate(2.0f); break;
            case ShortcutIds.ResumeLastPosition: ExecuteResumeLastPosition(); break;
            case ShortcutIds.NeverResumeThisFile: ExecuteNeverResumeThisFile(); break;
            case ShortcutIds.NeverResumeAnyFile: ExecuteNeverResumeAnyFile(); break;
            case ShortcutIds.ToggleContinuousPlay: SetContinuousPlay(!_settings.AutoPlayNext); break;
            case ShortcutIds.Mute: ToggleMute(); break;
            case ShortcutIds.VolumeUp: SetVolume(_settings.Volume + 5); break;
            case ShortcutIds.VolumeDown: SetVolume(_settings.Volume - 5); break;
            case ShortcutIds.LoadSubtitleFile: LoadSubtitleFile_Click(this, e); break;
            case ShortcutIds.SearchSubtitles: OnSearchSubtitlesRequested(); break;
            case ShortcutIds.SubtitleDelayEarlier: AdjustSubtitleDelayMs(-500); break;
            case ShortcutIds.SubtitleDelayLater: AdjustSubtitleDelayMs(500); break;
            case ShortcutIds.SubtitleDelayReset: AdjustSubtitleDelayMs(0); break;
        }
    }

    private void SetPlaybackRate(float rate)
    {
        if (_mediaPlayer is null) return;
        _mediaPlayer.SetRate(rate);
        SetStatus($"Speed: {rate}x");
    }

    private void AdjustSubtitleDelayMs(long deltaMs)
    {
        if (_mediaPlayer is null) return;
        _subtitleDelayUs = deltaMs == 0 ? 0 : _subtitleDelayUs + (deltaMs * 1000);
        _mediaPlayer.SetSpuDelay(_subtitleDelayUs);
        SetStatus($"Subtitle delay: {_subtitleDelayUs / 1000} ms");
    }

    partial void CancelPendingSubtitles();
    private void Preferences_Click(object sender, RoutedEventArgs e) => OnPreferencesRequested();
    private void SearchSubtitles_Click(object sender, RoutedEventArgs e) => OnSearchSubtitlesRequested();
    private void Shortcuts_Click(object sender, RoutedEventArgs e) => OnShortcutsRequested();
    private void PersonalizeWizard_Click(object sender, RoutedEventArgs e) => RunFirstLaunchWizard();

    private void RunFirstLaunchWizard()
    {
        var originalSkin = _settings.Skin;
        var wizard = new Views.FirstRunWizardWindow(_settings) { Owner = this };
        if (wizard.ShowDialog() == true)
        {
            _settings = wizard.UpdatedSettings;
            ApplySettingsToUi();
            _ = _settingsService.SaveAsync(_settings);
        }
        else
        {
            SkinService.ApplySkin(Application.Current, originalSkin);
        }
    }
    partial void OnPreferencesRequested();
    partial void OnSearchSubtitlesRequested();
    partial void OnShortcutsRequested();

    protected override void OnClosed(EventArgs e)
    {
        SaveCurrentPlaybackPosition();
        _resumePromptTimer.Stop();
        CancelPendingSubtitles();
        _uiTimer.Stop();
        _overlayHideTimer.Stop();
        _osdTimer.Stop();
        _hudReticleHideTimer.Stop();
        _minimalMenuHideTimer.Stop();
        _fullscreenPlaylistHideTimer.Stop();
        _overlayWindow?.Close();
        if (_playlistWindow is not null)
        {
            _playlistWindow.AllowRealClose = true;
            _playlistWindow.Close();
        }
        VideoView.MediaPlayer = null;
        VideoView.Dispose();
        _mediaPlayer?.Stop();
        _mediaPlayer?.Dispose();
        _libVlc?.Dispose();
        base.OnClosed(e);
    }
}
