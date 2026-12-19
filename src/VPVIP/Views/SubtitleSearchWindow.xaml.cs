using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Views;

public partial class SubtitleSearchWindow : Window
{
    private readonly OpenSubtitlesClient _client;
    private readonly AppSettings _settings;
    private readonly string? _videoPath;
    private CancellationTokenSource? _cts;

    public string? SelectedSubtitlePath { get; private set; }

    public SubtitleSearchWindow(OpenSubtitlesClient client, AppSettings settings, string? videoPath)
    {
        InitializeComponent();
        _client = client;
        _settings = settings;
        _videoPath = videoPath;

        LangBox.Text = settings.PreferredSubtitleLanguage;
        if (!string.IsNullOrWhiteSpace(videoPath))
        {
            var parsed = MediaFilenameParser.Parse(videoPath);
            TitleBox.Text = parsed.Title;
            YearBox.Text = parsed.Year?.ToString() ?? "";
            SeasonBox.Text = parsed.Season?.ToString() ?? "";
            EpisodeBox.Text = parsed.Episode?.ToString() ?? "";
            Loaded += (_, _) => _ = RunSearchAsync();
        }
    }

    private void Search_Click(object sender, RoutedEventArgs e) => _ = RunSearchAsync();

    private async Task RunSearchAsync()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        SearchBtn.IsEnabled = false;
        StatusLabel.Text = "Searching OpenSubtitles...";
        ResultsList.ItemsSource = null;

        int? year = int.TryParse(YearBox.Text, out var y) ? y : null;
        int? season = int.TryParse(SeasonBox.Text, out var s) ? s : null;
        int? episode = int.TryParse(EpisodeBox.Text, out var ep) ? ep : null;
        var media = new ParsedMediaInfo(TitleBox.Text.Trim(), year, season, episode, season.HasValue && episode.HasValue);

        string? hashHex = null;
        if (!string.IsNullOrWhiteSpace(_videoPath))
        {
            try { (hashHex, _) = await OpenSubtitlesHasher.ComputeHashAsync(_videoPath, ct); }
            catch { /* Ignore hash errors for small/inaccessible files */ }
        }

        var outcome = await _client.SearchAsync(media, hashHex, LangBox.Text.Trim(), _settings.OpenSubtitlesApiKey, ct);
        if (ct.IsCancellationRequested)
            return;

        SearchBtn.IsEnabled = true;
        if (outcome.Status == SubtitleSearchStatus.Success)
        {
            ResultsList.ItemsSource = outcome.Results;
            if (outcome.Results.Count > 0)
                ResultsList.SelectedIndex = 0;
            StatusLabel.Text = $"Found {outcome.Results.Count} subtitle(s).";
        }
        else
        {
            StatusLabel.Text = outcome.ErrorMessage ?? outcome.Status.ToString();
        }
    }

    private void Download_Click(object sender, RoutedEventArgs e) => _ = DownloadSelectedAsync();

    private void ResultsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => _ = DownloadSelectedAsync();

    private async Task DownloadSelectedAsync()
    {
        if (ResultsList.SelectedItem is not SubtitleCandidate candidate)
            return;

        DownloadBtn.IsEnabled = false;
        StatusLabel.Text = $"Downloading {candidate.FileName}...";

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        var content = await _client.DownloadSubtitleAsync(candidate.FileId, _settings.OpenSubtitlesApiKey, _cts.Token);
        if (string.IsNullOrEmpty(content))
        {
            DownloadBtn.IsEnabled = true;
            StatusLabel.Text = "Failed to download subtitle.";
            return;
        }

        var targetVideo = _videoPath ?? "subtitle.mkv";
        SelectedSubtitlePath = await SubtitleCoordinator.SaveSubtitleFileAsync(targetVideo, candidate.Language, content, _cts.Token);
        DialogResult = true;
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
        _cts?.Cancel();
        _cts?.Dispose();
        base.OnClosed(e);
    }
}
