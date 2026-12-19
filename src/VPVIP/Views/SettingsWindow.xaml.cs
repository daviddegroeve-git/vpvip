using System.Windows;
using VPVIP.Models;

namespace VPVIP.Views;

public partial class SettingsWindow : Window
{
    public AppSettings UpdatedSettings { get; }

    public SettingsWindow(AppSettings current)
    {
        InitializeComponent();
        UpdatedSettings = new AppSettings
        {
            PreferredSubtitleLanguage = current.PreferredSubtitleLanguage,
            OpenSubtitlesApiKey = current.OpenSubtitlesApiKey,
            AutoFetchSubtitles = current.AutoFetchSubtitles,
            SeekStepSeconds = current.SeekStepSeconds,
            Volume = current.Volume,
            IsMuted = current.IsMuted,
            RecentFiles = [.. current.RecentFiles]
        };

        LanguageBox.Text = UpdatedSettings.PreferredSubtitleLanguage;
        ApiKeyBox.Text = UpdatedSettings.OpenSubtitlesApiKey;
        AutoFetchCheck.IsChecked = UpdatedSettings.AutoFetchSubtitles;
        SeekStepBox.Text = UpdatedSettings.SeekStepSeconds.ToString();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        UpdatedSettings.PreferredSubtitleLanguage = string.IsNullOrWhiteSpace(LanguageBox.Text)
            ? "en"
            : LanguageBox.Text.Trim().ToLowerInvariant();
        UpdatedSettings.OpenSubtitlesApiKey = ApiKeyBox.Text.Trim();
        UpdatedSettings.AutoFetchSubtitles = AutoFetchCheck.IsChecked == true;
        if (int.TryParse(SeekStepBox.Text, out var step) && step > 0 && step <= 300)
            UpdatedSettings.SeekStepSeconds = step;

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
