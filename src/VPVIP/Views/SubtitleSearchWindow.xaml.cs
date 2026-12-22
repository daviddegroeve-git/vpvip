using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Navigation;
using Microsoft.Win32;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Views;

public partial class SubtitleSearchWindow : Window
{
    private readonly OpenSubtitlesClient _client;
    private readonly StremioSubtitlesClient _keylessClient;
    private AppSettings _settings;
    private readonly string? _videoPath;
    private readonly string _initialTitle = string.Empty;
    private readonly string _initialYear = string.Empty;
    private readonly string _initialSeason = string.Empty;
    private readonly string _initialEpisode = string.Empty;
    private CancellationTokenSource? _cts;
    private bool _isClosed;

    public string? SelectedSubtitlePath { get; private set; }
    public AppSettings? UpdatedSettings { get; private set; }

    public SubtitleSearchWindow(
        OpenSubtitlesClient client,
        StremioSubtitlesClient keylessClient,
        AppSettings settings,
        string? videoPath)
    {
        InitializeComponent();
        _client = client;
        _keylessClient = keylessClient;
        _settings = settings;
        _videoPath = videoPath;

        LangBox.Text = settings.PreferredSubtitleLanguage;
        SelectSourceInCombo(settings.SubtitleProvider);
        if (!string.IsNullOrWhiteSpace(videoPath))
        {
            var parsed = MediaFilenameParser.Parse(videoPath);
            _initialTitle = parsed.Title;
            _initialYear = parsed.Year?.ToString() ?? "";
            _initialSeason = parsed.Season?.ToString() ?? "";
            _initialEpisode = parsed.Episode?.ToString() ?? "";

            TitleBox.Text = _initialTitle;
            YearBox.Text = _initialYear;
            SeasonBox.Text = _initialSeason;
            EpisodeBox.Text = _initialEpisode;
            Loaded += (_, _) => _ = RunSearchAsync();
        }
    }

    private void Search_Click(object sender, RoutedEventArgs e) => _ = RunSearchAsync();

    private async Task RunSearchAsync()
    {
        _cts?.Cancel();
        var cts = new CancellationTokenSource();
        _cts = cts;
        var ct = cts.Token;

        var selectedSource = (SourceCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        var provider = SubtitleCoordinator.ResolveProvider(selectedSource, _settings.OpenSubtitlesApiKey);

        SearchBtn.IsEnabled = false;
        ApiHintBanner.Visibility = Visibility.Collapsed;
        StatusLabel.Text = provider == SubtitleProviderKind.Keyless
            ? "Searching subtitles (no-key)..."
            : "Searching OpenSubtitles...";
        ResultsList.ItemsSource = null;

        try
        {
            int? year = int.TryParse(YearBox.Text, out var y) ? y : null;
            int? season = int.TryParse(SeasonBox.Text, out var s) ? s : null;
            int? episode = int.TryParse(EpisodeBox.Text, out var ep) ? ep : null;
            var media = new ParsedMediaInfo(TitleBox.Text.Trim(), year, season, episode, season.HasValue && episode.HasValue);

            var matchesInitialMedia =
                string.Equals(TitleBox.Text.Trim(), _initialTitle, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(YearBox.Text.Trim(), _initialYear, StringComparison.Ordinal) &&
                string.Equals(SeasonBox.Text.Trim(), _initialSeason, StringComparison.Ordinal) &&
                string.Equals(EpisodeBox.Text.Trim(), _initialEpisode, StringComparison.Ordinal);

            string? hashHex = null;
            if (matchesInitialMedia && !string.IsNullOrWhiteSpace(_videoPath))
            {
                try { (hashHex, _) = await OpenSubtitlesHasher.ComputeHashAsync(_videoPath, ct); }
                catch { /* Ignore hash errors for small/inaccessible files */ }
            }

            SubtitleSearchOutcome outcome = provider == SubtitleProviderKind.Keyless
                ? await _keylessClient.SearchAsync(media, LangBox.Text.Trim(), hashHex, ct)
                : await _client.SearchAsync(media, hashHex, LangBox.Text.Trim(), _settings.OpenSubtitlesApiKey, ct);
            if (ct.IsCancellationRequested || _isClosed)
                return;

            if (outcome.Status == SubtitleSearchStatus.Success)
            {
                ResultsList.ItemsSource = outcome.Results;
                if (outcome.Results.Count > 0)
                    ResultsList.SelectedIndex = 0;
                StatusLabel.Text = $"Found {outcome.Results.Count} subtitle(s).";

                if (outcome.Results.Count == 0 && provider == SubtitleProviderKind.Keyless)
                {
                    ApiHintTitle.Text = "No subtitles found via No-Key source — Configure API for better results";
                    ApiHintBanner.Visibility = Visibility.Visible;
                }
            }
            else
            {
                StatusLabel.Text = outcome.ErrorMessage ?? outcome.Status.ToString();
                if (provider == SubtitleProviderKind.Keyless)
                {
                    ApiHintTitle.Text = "No-Key search returned no results — Configure API for better results";
                    ApiHintBanner.Visibility = Visibility.Visible;
                }
                else if (outcome.Status == SubtitleSearchStatus.ApiKeyMissing)
                {
                    ApiHintTitle.Text = "OpenSubtitles API key required";
                    ApiHintBanner.Visibility = Visibility.Visible;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on re-search or window close
        }
        finally
        {
            if (!_isClosed)
                SearchBtn.IsEnabled = true;
            if (ReferenceEquals(_cts, cts))
                _cts = null;
            cts.Dispose();
        }
    }

    private void Download_Click(object sender, RoutedEventArgs e) => _ = DownloadSelectedAsync();

    private void ResultsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => _ = DownloadSelectedAsync();

    private async Task DownloadSelectedAsync()
    {
        if (ResultsList.SelectedItem is not SubtitleCandidate candidate)
            return;

        DownloadBtn.IsEnabled = false;
        ResultsList.IsEnabled = false;
        StatusLabel.Text = $"Downloading {candidate.FileName}...";

        _cts?.Cancel();
        var cts = new CancellationTokenSource();
        _cts = cts;
        var ct = cts.Token;

        try
        {
            var content = candidate.Provider == SubtitleProviderKind.Keyless
                ? await _keylessClient.DownloadSubtitleAsync(candidate.ExternalId ?? string.Empty, ct)
                : await _client.DownloadSubtitleAsync(candidate.FileId, _settings.OpenSubtitlesApiKey, ct);
            if (ct.IsCancellationRequested || _isClosed)
                return;

            if (string.IsNullOrEmpty(content))
            {
                StatusLabel.Text = "Failed to download subtitle.";
                return;
            }

            var targetVideo = _videoPath ?? "subtitle.mkv";
            var saved = await SubtitleCoordinator.SaveSubtitleFileAsync(targetVideo, candidate.Language, content, ct);
            if (ct.IsCancellationRequested || _isClosed)
                return;

            SelectedSubtitlePath = saved;
            DialogResult = true;
        }
        catch (OperationCanceledException)
        {
            // Expected on cancel/close
        }
        finally
        {
            if (!_isClosed)
            {
                DownloadBtn.IsEnabled = true;
                ResultsList.IsEnabled = true;
            }
            if (ReferenceEquals(_cts, cts))
                _cts = null;
            cts.Dispose();
        }
    }

    private void SelectSourceInCombo(string? providerSetting)
    {
        var normalizedProvider = SettingsService.NormalizeSubtitleProvider(providerSetting);
        foreach (ComboBoxItem item in SourceCombo.Items)
        {
            if (string.Equals(item.Tag as string, normalizedProvider, StringComparison.OrdinalIgnoreCase))
            {
                SourceCombo.SelectedItem = item;
                return;
            }
        }
        SourceCombo.SelectedIndex = 0;
    }

    private void ConfigApi_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SettingsWindow(_settings, initialTabIndex: 0, focusApiKey: true) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _settings = dlg.UpdatedSettings;
            UpdatedSettings = dlg.UpdatedSettings;
            LangBox.Text = _settings.PreferredSubtitleLanguage;
            SelectSourceInCombo(_settings.SubtitleProvider);
            _ = RunSearchAsync();
        }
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

    private void LoadLocal_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Load Subtitle File",
            Filter = "Subtitle Files|*.srt;*.ass;*.ssa;*.vtt;*.sub|All Files|*.*"
        };
        if (dlg.ShowDialog(this) == true)
        {
            SelectedSubtitlePath = dlg.FileName;
            DialogResult = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    protected override void OnClosed(EventArgs e)
    {
        _isClosed = true;
        _cts?.Cancel();
        base.OnClosed(e);
    }
}
