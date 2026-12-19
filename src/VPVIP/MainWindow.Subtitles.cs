using System.Net.Http;
using System.Windows;
using VPVIP.Models;
using VPVIP.Services;
using VPVIP.Views;

namespace VPVIP;

public partial class MainWindow
{
    private static readonly HttpClient SharedHttpClient = new();
    private readonly OpenSubtitlesClient _openSubtitlesClient = new(SharedHttpClient);
    private readonly SubtitleCoordinator _subtitleCoordinator = new(new LocalSubtitleFinder(), new OpenSubtitlesClient(SharedHttpClient));
    private CancellationTokenSource? _subtitleCts;

    private SubtitleCoordinator Coordinator => _subtitleCoordinator;

    partial void OnMediaOpenedForSubtitles(string filePath)
    {
        _subtitleCts?.Cancel();
        _subtitleCts?.Dispose();
        _subtitleCts = new CancellationTokenSource();
        var ct = _subtitleCts.Token;

        _ = ResolveSubtitlesInBackgroundAsync(filePath, ct);
    }

    private async Task ResolveSubtitlesInBackgroundAsync(string filePath, CancellationToken ct)
    {
        try
        {
            // Give LibVLC a moment to parse embedded subtitle tracks if any
            await Task.Delay(600, ct);

            if (_mediaPlayer is not null && _mediaPlayer.SpuCount > 0)
            {
                var pref = _settings.PreferredSubtitleLanguage;
                var embeddedMatch = _mediaPlayer.SpuDescription.FirstOrDefault(t =>
                    t.Id > 0 && !string.IsNullOrWhiteSpace(t.Name) &&
                    t.Name.Contains(pref, StringComparison.OrdinalIgnoreCase));
                if (embeddedMatch.Id > 0)
                {
                    _mediaPlayer.SetSpu(embeddedMatch.Id);
                    SetStatus($"Embedded subtitle: {embeddedMatch.Name}");
                    RefreshTrackMenus();
                    return;
                }
            }

            var progress = new Progress<string>(msg =>
            {
                if (!ct.IsCancellationRequested)
                    SetStatus(msg);
            });

            var result = await Coordinator.ResolveSubtitleAsync(filePath, _settings, progress, ct);
            if (ct.IsCancellationRequested || result.Source == SubtitleResolutionSource.Cancelled)
                return;

            if (result.SubtitlePath is not null)
                AttachSubtitleFile(result.SubtitlePath);
            else
                SetStatus(result.StatusMessage);
        }
        catch (OperationCanceledException)
        {
            // Expected when switching videos rapidly
        }
    }

    partial void OnPreferencesRequested()
    {
        var dlg = new SettingsWindow(_settings) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _settings = dlg.UpdatedSettings;
            ApplySettingsToUi();
            _ = _settingsService.SaveAsync(_settings);
        }
    }

    partial void OnSearchSubtitlesRequested()
    {
        var dlg = new SubtitleSearchWindow(_openSubtitlesClient, _settings, _currentFilePath) { Owner = this };
        if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.SelectedSubtitlePath))
            AttachSubtitleFile(dlg.SelectedSubtitlePath);
    }

    partial void OnShortcutsRequested()
    {
        var dlg = new ShortcutsWindow { Owner = this };
        dlg.ShowDialog();
    }
}
