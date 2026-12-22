using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Views;

public partial class FirstRunWizardWindow : Window
{
    private readonly HashSet<string> _completedGroups = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _autoCloseTimer;
    private int _autoCloseSecondsRemaining;
    private string _activeGroup = string.Empty;
    private string _selectedSkinId = SkinService.DefaultSkinId;

    public AppSettings UpdatedSettings { get; }

    public FirstRunWizardWindow(AppSettings current)
    {
        InitializeComponent();

        _autoCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _autoCloseTimer.Tick += (_, _) =>
        {
            _autoCloseSecondsRemaining--;
            if (_autoCloseSecondsRemaining <= 0)
            {
                _autoCloseTimer.Stop();
                Finish_Click(this, new RoutedEventArgs());
            }
            else
            {
                AutoCloseCountdownText.Text = $"Opening your player in {_autoCloseSecondsRemaining}s...";
            }
        };
        Closed += (_, _) => _autoCloseTimer.Stop();

        UpdatedSettings = new AppSettings
        {
            HasCompletedOnboarding = current.HasCompletedOnboarding,
            PreferredSubtitleLanguage = current.PreferredSubtitleLanguage,
            OpenSubtitlesApiKey = current.OpenSubtitlesApiKey,
            SubtitleProvider = SettingsService.NormalizeSubtitleProvider(current.SubtitleProvider),
            AutoFetchSubtitles = current.AutoFetchSubtitles,
            SubtitlesBackground = current.SubtitlesBackground,
            ShowRemainingTime = current.ShowRemainingTime,
            SeekStepSeconds = current.SeekStepSeconds,
            Volume = current.Volume,
            IsMuted = current.IsMuted,
            RememberLastPosition = current.RememberLastPosition,
            AutoPlayNext = current.AutoPlayNext,
            PlaylistDetached = current.PlaylistDetached,
            Skin = SkinService.NormalizeSkinId(current.Skin),
            RecentFiles = current.RecentFiles is null ? [] : [.. current.RecentFiles],
            Shortcuts = current.Shortcuts is null ? [] : new Dictionary<string, string>(current.Shortcuts),
            LastPositions = current.LastPositions is null ? [] : new Dictionary<string, long>(current.LastPositions),
            NeverAskResumeFiles = current.NeverAskResumeFiles is null ? [] : [.. current.NeverAskResumeFiles],
            LastFolderFiles = current.LastFolderFiles is null ? [] : new Dictionary<string, string>(current.LastFolderFiles),
            NeverAskResumeFolders = current.NeverAskResumeFolders is null ? [] : [.. current.NeverAskResumeFolders]
        };

        LoadControlsFromSettings();
    }

    private void LoadControlsFromSettings()
    {
        _selectedSkinId = SkinService.NormalizeSkinId(UpdatedSettings.Skin);
        UpdateSkinCardSelection();

        ShowRemainingTimeCheck.IsChecked = UpdatedSettings.ShowRemainingTime;
        PlaylistDetachedCheck.IsChecked = UpdatedSettings.PlaylistDetached;

        LanguageCombo.ItemsSource = SettingsService.SubtitleLanguages;
        LanguageCombo.SelectedItem = SettingsService.SubtitleLanguages
            .FirstOrDefault(l => string.Equals(l.Code, UpdatedSettings.PreferredSubtitleLanguage, StringComparison.OrdinalIgnoreCase))
            ?? SettingsService.SubtitleLanguages[0];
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
        SubtitlesBackgroundCheck.IsChecked = UpdatedSettings.SubtitlesBackground;

        RememberPositionCheck.IsChecked = UpdatedSettings.RememberLastPosition;
        AutoPlayNextCheck.IsChecked = UpdatedSettings.AutoPlayNext;
        SeekStepBox.Text = UpdatedSettings.SeekStepSeconds.ToString();
        VolumeSlider.Value = Math.Clamp(UpdatedSettings.Volume, 0, 100);
        VolumeValueText.Text = $"{(int)VolumeSlider.Value}%";

        UpdateShortcutsStatusText();
    }

    private void ShowStep(UIElement activePanel)
    {
        IntroPanel.Visibility = activePanel == IntroPanel ? Visibility.Visible : Visibility.Collapsed;
        GroupsPanel.Visibility = activePanel == GroupsPanel ? Visibility.Visible : Visibility.Collapsed;
        ConfigPanel.Visibility = activePanel == ConfigPanel ? Visibility.Visible : Visibility.Collapsed;
        ContinuePromptPanel.Visibility = activePanel == ContinuePromptPanel ? Visibility.Visible : Visibility.Collapsed;
        AllDonePanel.Visibility = activePanel == AllDonePanel ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateGroupCardsState()
    {
        ApplyCardState("look", GroupLookBtn, GroupLookTitle, GroupLookDesc, GroupLookStatus);
        ApplyCardState("subtitles", GroupSubtitlesBtn, GroupSubtitlesTitle, GroupSubtitlesDesc, GroupSubtitlesStatus);
        ApplyCardState("playback", GroupPlaybackBtn, GroupPlaybackTitle, GroupPlaybackDesc, GroupPlaybackStatus);
        ApplyCardState("controls", GroupControlsBtn, GroupControlsTitle, GroupControlsDesc, GroupControlsStatus);
    }

    private void ApplyCardState(string groupKey, Button cardBtn, TextBlock title, TextBlock desc, TextBlock status)
    {
        bool isDone = _completedGroups.Contains(groupKey);
        cardBtn.Opacity = isDone ? 0.55 : 1.0;
        if (isDone)
        {
            status.Text = "✓ Completed (click to edit)";
            status.Foreground = (Brush)FindResource("TextMuted");
            title.Foreground = (Brush)FindResource("TextMuted");
        }
        else
        {
            status.Text = "Configure →";
            status.Foreground = (Brush)FindResource("AccentBrush");
            title.Foreground = (Brush)FindResource("TextPrimary");
        }
    }

    private void TakeControl_Click(object sender, RoutedEventArgs e)
    {
        UpdateGroupCardsState();
        ShowStep(GroupsPanel);
    }

    private void SelectGroup_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string groupKey)
            return;

        _activeGroup = groupKey;
        LookConfigPanel.Visibility = groupKey == "look" ? Visibility.Visible : Visibility.Collapsed;
        SubtitlesConfigPanel.Visibility = groupKey == "subtitles" ? Visibility.Visible : Visibility.Collapsed;
        PlaybackConfigPanel.Visibility = groupKey == "playback" ? Visibility.Visible : Visibility.Collapsed;
        ControlsConfigPanel.Visibility = groupKey == "controls" ? Visibility.Visible : Visibility.Collapsed;

        (ConfigTitleText.Text, ConfigSubtitleText.Text) = groupKey switch
        {
            "look" => ("Look & Experience", "Choose your visual theme and how VPVIP displays time and playlists."),
            "subtitles" => ("Subtitles & Languages", "Set up automatic subtitle discovery and readability."),
            "playback" => ("Playback & Resume", "Tailor how VPVIP remembers progress and advances between videos."),
            "controls" => ("Controls & Shortcuts", "Review mouse gestures and customize keyboard shortcuts."),
            _ => ("Configure", string.Empty)
        };

        ShowStep(ConfigPanel);
    }

    private void BackToGroups_Click(object sender, RoutedEventArgs e)
    {
        UpdateGroupCardsState();
        ShowStep(GroupsPanel);
    }

    private void SaveGroup_Click(object sender, RoutedEventArgs e)
    {
        SaveActiveGroupToSettings();
        _completedGroups.Add(_activeGroup);

        int doneCount = _completedGroups.Count;
        if (doneCount >= 4)
        {
            _autoCloseSecondsRemaining = 4;
            AutoCloseCountdownText.Text = $"Opening your player in {_autoCloseSecondsRemaining}s...";
            _autoCloseTimer.Start();
            ShowStep(AllDonePanel);
            return;
        }

        ContinueHeadingText.Text = "Do you want to continue making VPVIP yours?";
        ContinueProgressText.Text = $"{doneCount} of 4 feature groups configured so far.";
        ContinueYesBtn.Content = "Yes, Show Groups";
        ShowStep(ContinuePromptPanel);
    }

    private void SaveActiveGroupToSettings()
    {
        switch (_activeGroup)
        {
            case "look":
                UpdatedSettings.Skin = _selectedSkinId;
                UpdatedSettings.ShowRemainingTime = ShowRemainingTimeCheck.IsChecked == true;
                UpdatedSettings.PlaylistDetached = PlaylistDetachedCheck.IsChecked == true;
                break;

            case "subtitles":
                UpdatedSettings.PreferredSubtitleLanguage = (LanguageCombo.SelectedItem as SubtitleLanguageOption)?.Code ?? "en";
                UpdatedSettings.OpenSubtitlesApiKey = ApiKeyBox.Text.Trim();
                UpdatedSettings.SubtitleProvider = SettingsService.NormalizeSubtitleProvider(
                    (SubtitleProviderCombo.SelectedItem as ComboBoxItem)?.Tag as string);
                UpdatedSettings.AutoFetchSubtitles = AutoFetchCheck.IsChecked == true;
                UpdatedSettings.SubtitlesBackground = SubtitlesBackgroundCheck.IsChecked == true;
                break;

            case "playback":
                UpdatedSettings.RememberLastPosition = RememberPositionCheck.IsChecked == true;
                UpdatedSettings.AutoPlayNext = AutoPlayNextCheck.IsChecked == true;
                if (int.TryParse(SeekStepBox.Text, out var step) && step > 0 && step <= 300)
                    UpdatedSettings.SeekStepSeconds = step;
                UpdatedSettings.Volume = (int)Math.Clamp(VolumeSlider.Value, 0, 100);
                break;
        }
    }

    private void ContinueYes_Click(object sender, RoutedEventArgs e)
    {
        UpdateGroupCardsState();
        ShowStep(GroupsPanel);
    }

    private void SelectSkinCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string skinId)
            return;

        _selectedSkinId = SkinService.NormalizeSkinId(skinId);
        SkinService.ApplySkin(Application.Current, _selectedSkinId);
        UpdateSkinCardSelection();
    }

    private void UpdateSkinCardSelection()
    {
        var skin = SkinService.GetSkin(_selectedSkinId);
        SkinDescriptionText.Text = skin.Description;

        ApplySkinCardHighlight(SkinCardObsidian, "obsidian-spatial");
        ApplySkinCardHighlight(SkinCardAether, "aether-editorial");
        ApplySkinCardHighlight(SkinCardKinetic, "kinetic-hud");
    }

    private void ApplySkinCardHighlight(Button card, string skinId)
    {
        bool isSelected = string.Equals(_selectedSkinId, skinId, StringComparison.OrdinalIgnoreCase);
        card.BorderBrush = (Brush)FindResource(isSelected ? "AccentBrush" : "BorderSubtle");
        card.BorderThickness = new Thickness(isSelected ? 2 : 1);
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (VolumeValueText is not null)
            VolumeValueText.Text = $"{(int)e.NewValue}%";
    }

    private void OpenShortcutsEditor_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new ShortcutsWindow(UpdatedSettings.Shortcuts) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            UpdatedSettings.Shortcuts = dlg.UpdatedShortcuts;
            UpdateShortcutsStatusText();
        }
    }

    private void UpdateShortcutsStatusText()
    {
        int customCount = UpdatedSettings.Shortcuts?.Count ?? 0;
        ShortcutsStatusText.Text = customCount > 0
            ? $"{customCount} custom shortcut override(s) active."
            : "Using default VPVIP keyboard & mouse bindings.";
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        UpdatedSettings.HasCompletedOnboarding = true;
        DialogResult = true;
        Close();
    }

    private void Finish_Click(object sender, RoutedEventArgs e)
    {
        UpdatedSettings.HasCompletedOnboarding = true;
        DialogResult = true;
        Close();
    }
}
