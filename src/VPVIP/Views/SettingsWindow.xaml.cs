using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Views;

public partial class SettingsWindow : Window
{
    private bool _showAdvanced;
    private readonly Dictionary<string, string> _workingShortcuts;
    private readonly string _originalSkin;
    private bool _suppressSkinPreview;

    public AppSettings UpdatedSettings { get; }

    public SettingsWindow(AppSettings current, int initialTabIndex = 0, bool focusApiKey = false)
    {
        InitializeComponent();
        if (initialTabIndex >= 0 && initialTabIndex < SettingsTabs.Items.Count)
            SettingsTabs.SelectedIndex = initialTabIndex;
        if (focusApiKey)
            Loaded += (_, _) => { ApiKeyBox.Focus(); ApiKeyBox.SelectAll(); };
        _workingShortcuts = current.Shortcuts is null
            ? []
            : new Dictionary<string, string>(current.Shortcuts);

        UpdatedSettings = new AppSettings
        {
            PreferredSubtitleLanguage = current.PreferredSubtitleLanguage,
            OpenSubtitlesApiKey = current.OpenSubtitlesApiKey,
            SubtitleProvider = SettingsService.NormalizeSubtitleProvider(current.SubtitleProvider),
            AutoFetchSubtitles = current.AutoFetchSubtitles,
            SeekStepSeconds = current.SeekStepSeconds,
            Volume = current.Volume,
            IsMuted = current.IsMuted,
            RememberLastPosition = current.RememberLastPosition,
            AutoPlayNext = current.AutoPlayNext,
            PlaylistDetached = current.PlaylistDetached,
            Skin = SkinService.NormalizeSkinId(current.Skin),
            RecentFiles = [.. current.RecentFiles],
            Shortcuts = new Dictionary<string, string>(_workingShortcuts),
            LastPositions = current.LastPositions is null ? [] : new Dictionary<string, long>(current.LastPositions),
            NeverAskResumeFiles = current.NeverAskResumeFiles is null ? [] : [.. current.NeverAskResumeFiles],
            LastFolderFiles = current.LastFolderFiles is null ? [] : new Dictionary<string, string>(current.LastFolderFiles),
            NeverAskResumeFolders = current.NeverAskResumeFolders is null ? [] : [.. current.NeverAskResumeFolders]
        };

        _originalSkin = UpdatedSettings.Skin;
        _suppressSkinPreview = true;
        SkinCombo.ItemsSource = SkinService.Catalog;
        var currentSkin = SkinService.GetSkin(_originalSkin);
        SkinCombo.SelectedItem = currentSkin;
        SkinDescriptionText.Text = currentSkin.Description;
        _suppressSkinPreview = false;

        LanguageBox.Text = UpdatedSettings.PreferredSubtitleLanguage;
        ApiKeyBox.Text = UpdatedSettings.OpenSubtitlesApiKey;
        foreach (ComboBoxItem item in SubtitleProviderCombo.Items)
        {
            if (string.Equals(item.Tag as string, UpdatedSettings.SubtitleProvider, StringComparison.OrdinalIgnoreCase))
            {
                SubtitleProviderCombo.SelectedItem = item;
                break;
            }
        }
        if (SubtitleProviderCombo.SelectedItem is null)
            SubtitleProviderCombo.SelectedIndex = 0;
        AutoFetchCheck.IsChecked = UpdatedSettings.AutoFetchSubtitles;
        RememberPositionCheck.IsChecked = UpdatedSettings.RememberLastPosition;
        AutoPlayNextCheck.IsChecked = UpdatedSettings.AutoPlayNext;
        PlaylistDetachedCheck.IsChecked = UpdatedSettings.PlaylistDetached;
        SeekStepBox.Text = UpdatedSettings.SeekStepSeconds.ToString();

        RebuildShortcutsList();
    }

    private void OpenSubtitlesLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch { }
        e.Handled = true;
    }

    private void ToggleAdvanced_Click(object sender, RoutedEventArgs e)
    {
        _showAdvanced = !_showAdvanced;
        ToggleAdvancedBtn.Content = _showAdvanced ? "Show Common Only" : "Advanced...";
        ShortcutsHintText.Text = _showAdvanced
            ? "Showing all functions by section. Click a box and press any key combination."
            : "Showing common shortcuts. Click a box and press any key combination.";
        RebuildShortcutsList();
    }

    private void ResetShortcuts_Click(object sender, RoutedEventArgs e)
    {
        _workingShortcuts.Clear();
        RebuildShortcutsList();
    }

    private void RebuildShortcutsList()
    {
        ShortcutsPanel.Children.Clear();

        if (!_showAdvanced)
        {
            foreach (var def in ShortcutService.Catalog.Where(c => c.IsCommon))
                ShortcutsPanel.Children.Add(CreateShortcutRow(def));
            return;
        }

        var sections = ShortcutService.Catalog.GroupBy(c => c.Section);
        foreach (var group in sections)
        {
            var header = new TextBlock
            {
                Text = group.Key,
                FontSize = 13,
                FontWeight = FontWeight.FromOpenTypeWeight(600),
                Foreground = (Brush)FindResource("AccentBrush"),
                Margin = new Thickness(0, 10, 0, 6)
            };
            ShortcutsPanel.Children.Add(header);

            foreach (var def in group)
                ShortcutsPanel.Children.Add(CreateShortcutRow(def));
        }
    }

    private UIElement CreateShortcutRow(ShortcutDefinition def)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var label = new TextBlock
        {
            Text = def.DisplayName,
            Foreground = (Brush)FindResource("TextPrimary"),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(label, 0);

        var keyBox = new TextBox
        {
            Text = ShortcutService.GetEffectiveGesture(def.Id, _workingShortcuts),
            IsReadOnly = true,
            Background = (Brush)FindResource("BgSurface"),
            Foreground = (Brush)FindResource("TextPrimary"),
            BorderBrush = (Brush)FindResource("BorderSubtle"),
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(8, 0, 4, 0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            ToolTip = "Click here and press a key or key combination (e.g. Ctrl+Shift+A)"
        };

        keyBox.GotFocus += (_, _) => keyBox.BorderBrush = (Brush)FindResource("AccentBrush");
        keyBox.LostFocus += (_, _) => keyBox.BorderBrush = (Brush)FindResource("BorderSubtle");
        keyBox.PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Tab)
                return;

            e.Handled = true;
            var gesture = ShortcutService.FormatGesture(key, Keyboard.Modifiers);
            if (gesture is null)
                return;

            _workingShortcuts[def.Id] = gesture;
            keyBox.Text = gesture;
        };
        Grid.SetColumn(keyBox, 1);

        var clearBtn = new Button
        {
            Content = "Clear",
            Style = (Style)FindResource("TransportButtonStyle"),
            Padding = new Thickness(8, 4, 8, 4)
        };
        clearBtn.Click += (_, _) =>
        {
            _workingShortcuts[def.Id] = string.Empty;
            keyBox.Text = string.Empty;
        };
        Grid.SetColumn(clearBtn, 2);

        var defaultBtn = new Button
        {
            Content = "Set as Default",
            Style = (Style)FindResource("TransportButtonStyle"),
            Padding = new Thickness(8, 4, 8, 4),
            ToolTip = string.IsNullOrEmpty(def.DefaultGesture)
                ? "Restore original shortcut (none)"
                : $"Restore original shortcut ({def.DefaultGesture})"
        };
        defaultBtn.Click += (_, _) =>
        {
            _workingShortcuts.Remove(def.Id);
            keyBox.Text = def.DefaultGesture;
        };
        Grid.SetColumn(defaultBtn, 3);

        grid.Children.Add(label);
        grid.Children.Add(keyBox);
        grid.Children.Add(clearBtn);
        grid.Children.Add(defaultBtn);
        return grid;
    }

    private void ClearPositions_Click(object sender, RoutedEventArgs e)
    {
        UpdatedSettings.LastPositions.Clear();
        UpdatedSettings.NeverAskResumeFiles.Clear();
        UpdatedSettings.LastFolderFiles.Clear();
        UpdatedSettings.NeverAskResumeFolders.Clear();
        ClearPositionsBtn.Content = "Cleared!";
        ClearPositionsBtn.IsEnabled = false;
    }

    private void SkinCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSkinPreview || SkinCombo.SelectedItem is not SkinDefinition skin)
            return;

        SkinDescriptionText.Text = skin.Description;
        SkinService.ApplySkin(Application.Current, skin.Id);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        UpdatedSettings.Skin = (SkinCombo.SelectedItem as SkinDefinition)?.Id ?? SkinService.DefaultSkinId;
        UpdatedSettings.PreferredSubtitleLanguage = string.IsNullOrWhiteSpace(LanguageBox.Text)
            ? "en"
            : LanguageBox.Text.Trim().ToLowerInvariant();
        UpdatedSettings.OpenSubtitlesApiKey = ApiKeyBox.Text.Trim();
        UpdatedSettings.SubtitleProvider = SettingsService.NormalizeSubtitleProvider(
            (SubtitleProviderCombo.SelectedItem as ComboBoxItem)?.Tag as string);
        UpdatedSettings.AutoFetchSubtitles = AutoFetchCheck.IsChecked == true;
        UpdatedSettings.RememberLastPosition = RememberPositionCheck.IsChecked == true;
        UpdatedSettings.AutoPlayNext = AutoPlayNextCheck.IsChecked == true;
        UpdatedSettings.PlaylistDetached = PlaylistDetachedCheck.IsChecked == true;
        if (int.TryParse(SeekStepBox.Text, out var step) && step > 0 && step <= 300)
            UpdatedSettings.SeekStepSeconds = step;
        UpdatedSettings.Shortcuts = new Dictionary<string, string>(_workingShortcuts);

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        SkinService.ApplySkin(Application.Current, _originalSkin);
        DialogResult = false;
    }
}
