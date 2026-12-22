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

        UpdatedSettings = new AppSettings
        {
            HasCompletedOnboarding = current.HasCompletedOnboarding,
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
            Shortcuts = current.Shortcuts is null ? [] : new Dictionary<string, string>(current.Shortcuts),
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
        RememberPositionCheck.IsChecked = UpdatedSettings.RememberLastPosition;
        AutoPlayNextCheck.IsChecked = UpdatedSettings.AutoPlayNext;
        PlaylistDetachedCheck.IsChecked = UpdatedSettings.PlaylistDetached;
        SeekStepBox.Text = UpdatedSettings.SeekStepSeconds.ToString();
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
        UpdatedSettings.PreferredSubtitleLanguage = (LanguageCombo.SelectedItem as SubtitleLanguageOption)?.Code ?? "en";
        UpdatedSettings.OpenSubtitlesApiKey = ApiKeyBox.Text.Trim();
        UpdatedSettings.SubtitleProvider = SettingsService.NormalizeSubtitleProvider(
            (SubtitleProviderCombo.SelectedItem as ComboBoxItem)?.Tag as string);
        UpdatedSettings.AutoFetchSubtitles = AutoFetchCheck.IsChecked == true;
        UpdatedSettings.RememberLastPosition = RememberPositionCheck.IsChecked == true;
        UpdatedSettings.AutoPlayNext = AutoPlayNextCheck.IsChecked == true;
        UpdatedSettings.PlaylistDetached = PlaylistDetachedCheck.IsChecked == true;
        if (int.TryParse(SeekStepBox.Text, out var step) && step > 0 && step <= 300)
            UpdatedSettings.SeekStepSeconds = step;

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        SkinService.ApplySkin(Application.Current, _originalSkin);
        DialogResult = false;
    }
}
