using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Views;

public partial class PlaylistControl : UserControl
{
    public ObservableCollection<PlaylistItem> Items { get; } = [];

    public event Action<string>? PlayRequested;
    public event Action? DetachOrDockRequested;
    public event Action? CloseRequested;
    public event Action<bool>? PinToggled;
    public event Action<bool>? ContinuousPlayToggled;

    public bool IsPinned { get; private set; }
    public bool IsContinuousPlay { get; private set; } = true;

    public PlaylistControl()
    {
        InitializeComponent();
        ItemsListBox.ItemsSource = Items;
    }

    public void SetPinned(bool pinned)
    {
        IsPinned = pinned;
        PinRotate.Angle = pinned ? 0 : -45;
        PinIcon.Fill = (System.Windows.Media.Brush)FindResource(pinned ? "AccentBrush" : "TextMuted");
    }

    public void SetContinuousPlay(bool enabled)
    {
        IsContinuousPlay = enabled;
        ContinuousPlayBtn.Content = enabled ? "↻ Continuous: On" : "↻ Continuous: Off";
        ContinuousPlayBtn.Style = (Style)FindResource(enabled ? "PrimaryTransportButtonStyle" : "TransportButtonStyle");
    }

    public void SetDetachedState(bool isDetached) =>
        DetachDockBtn.Content = isDetached ? "Attach" : "Detach";

    public void HighlightPlayingFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        for (int i = 0; i < Items.Count; i++)
        {
            if (string.Equals(Items[i].FilePath, filePath, StringComparison.OrdinalIgnoreCase))
            {
                ItemsListBox.SelectedIndex = i;
                ItemsListBox.ScrollIntoView(Items[i]);
                return;
            }
        }
    }

    public string? GetAdjacentItem(string? currentFilePath, int offset)
    {
        if (Items.Count == 0 || offset == 0)
            return null;

        if (string.IsNullOrWhiteSpace(currentFilePath))
            return offset > 0 ? Items[0].FilePath : Items[^1].FilePath;

        int idx = -1;
        for (int i = 0; i < Items.Count; i++)
        {
            if (string.Equals(Items[i].FilePath, currentFilePath, StringComparison.OrdinalIgnoreCase))
            {
                idx = i;
                break;
            }
        }

        if (idx < 0)
            return null;

        int target = idx + offset;
        return target >= 0 && target < Items.Count ? Items[target].FilePath : null;
    }

    public void AddFiles(IEnumerable<string> filePaths)
    {
        foreach (var path in filePaths)
        {
            if (string.IsNullOrWhiteSpace(path))
                continue;
            if (!Items.Any(i => string.Equals(i.FilePath, path, StringComparison.OrdinalIgnoreCase)))
                Items.Add(new PlaylistItem(path, Path.GetFileName(path)));
        }
    }

    public async Task LoadVipFileAsync(string vipPath, bool playFirst = false)
    {
        var loaded = await PlaylistService.LoadAsync(vipPath);
        Items.Clear();
        foreach (var item in loaded)
            Items.Add(item);

        if (playFirst && Items.Count > 0)
            PlayRequested?.Invoke(Items[0].FilePath);
    }

    public async Task PromptOpenVipAsync(Window owner)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Open Very Important Playlist",
            Filter = "Very Important Playlist (*.vip)|*.vip|All Files|*.*"
        };
        if (dlg.ShowDialog(owner) == true)
            await LoadVipFileAsync(dlg.FileName, playFirst: true);
    }

    public async Task PromptSaveVipAsync(Window owner)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Save Very Important Playlist",
            Filter = "Very Important Playlist (*.vip)|*.vip",
            DefaultExt = ".vip",
            FileName = "playlist.vip"
        };
        if (dlg.ShowDialog(owner) == true)
            await PlaylistService.SaveAsync(dlg.FileName, Items.ToList());
    }

    private void AddFiles_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Add Videos to Playlist",
            Multiselect = true,
            Filter = "Video Files|*.mkv;*.mp4;*.avi;*.mov;*.wmv;*.webm;*.flv;*.m4v;*.ts;*.mpg;*.mpeg|All Files|*.*"
        };
        if (dlg.ShowDialog(Window.GetWindow(this)) == true)
            AddFiles(dlg.FileNames);
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Add Video Folder to Playlist" };
        if (dlg.ShowDialog(Window.GetWindow(this)) == true)
            AddFiles(PlaylistService.CollectVideosFromFolder(dlg.FolderName));
    }

    private void OpenVip_Click(object sender, RoutedEventArgs e)
    {
        var owner = Window.GetWindow(this);
        if (owner is not null)
            _ = PromptOpenVipAsync(owner);
    }

    private void SaveVip_Click(object sender, RoutedEventArgs e)
    {
        var owner = Window.GetWindow(this);
        if (owner is not null)
            _ = PromptSaveVipAsync(owner);
    }

    private void RemoveSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = ItemsListBox.SelectedItems.Cast<PlaylistItem>().ToList();
        foreach (var item in selected)
            Items.Remove(item);
    }

    private void Clear_Click(object sender, RoutedEventArgs e) => Items.Clear();

    private void ContinuousPlay_Click(object sender, RoutedEventArgs e)
    {
        SetContinuousPlay(!IsContinuousPlay);
        ContinuousPlayToggled?.Invoke(IsContinuousPlay);
    }
    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        SetPinned(!IsPinned);
        PinToggled?.Invoke(IsPinned);
    }

    private void DetachDock_Click(object sender, RoutedEventArgs e) => DetachOrDockRequested?.Invoke();
    private void Close_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private void ItemsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsListBox.SelectedItem is PlaylistItem item)
            PlayRequested?.Invoke(item.FilePath);
    }

    private void Control_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Control_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
            return;

        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                AddFiles(PlaylistService.CollectVideosFromFolder(path));
            }
            else if (string.Equals(Path.GetExtension(path), ".vip", StringComparison.OrdinalIgnoreCase))
            {
                await LoadVipFileAsync(path, playFirst: false);
            }
            else if (FolderNavigationService.SupportedVideoExtensions.Contains(Path.GetExtension(path)))
            {
                AddFiles([path]);
            }
        }
    }
}
