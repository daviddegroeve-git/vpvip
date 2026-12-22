using System.Net.Http;
using System.Text.RegularExpressions;
using System.Windows;
using VPVIP.Models;
using VPVIP.Services;
using VPVIP.Views;

namespace VPVIP;

public partial class MainWindow
{
    private static readonly HttpClient SharedHttpClient = new();
    private readonly OpenSubtitlesClient _openSubtitlesClient = new(SharedHttpClient);
    private readonly StremioSubtitlesClient _keylessClient = new(SharedHttpClient);
    private SubtitleCoordinator? _subtitleCoordinator;
    private CancellationTokenSource? _subtitleCts;

    private SubtitleCoordinator GetCoordinator() =>
        _subtitleCoordinator ??= new SubtitleCoordinator(new LocalSubtitleFinder(), _openSubtitlesClient, _keylessClient);

    partial void CancelPendingSubtitles()
    {
        _subtitleCts?.Cancel();
        _subtitleCts = null;
    }

    partial void OnMediaOpenedForSubtitles(string filePath)
    {
        _subtitleCts?.Cancel();
        var cts = new CancellationTokenSource();
        _subtitleCts = cts;
        _ = ResolveSubtitlesInBackgroundAsync(filePath, cts);
    }

    private async Task ResolveSubtitlesInBackgroundAsync(string filePath, CancellationTokenSource cts)
    {
        var ct = cts.Token;
        try
        {
            await Task.Delay(600, ct);

            if (_mediaPlayer is not null && !ct.IsCancellationRequested && _mediaPlayer.SpuCount > 0)
            {
                var pref = _settings.PreferredSubtitleLanguage;
                if (!string.IsNullOrWhiteSpace(pref))
                {
                    var embeddedMatch = _mediaPlayer.SpuDescription.FirstOrDefault(t =>
                        t.Id > 0 && !string.IsNullOrWhiteSpace(t.Name) && MatchesLanguageToken(t.Name, pref));
                    if (embeddedMatch.Id > 0)
                    {
                        _mediaPlayer.SetSpu(embeddedMatch.Id);
                        SetStatus($"Embedded subtitle: {embeddedMatch.Name}");
                        RefreshTrackMenus();
                        return;
                    }
                }
            }

            var progress = new Progress<string>(msg =>
            {
                if (!ct.IsCancellationRequested)
                    SetStatus(msg);
            });

            var result = await GetCoordinator().ResolveSubtitleAsync(filePath, _settings, progress, ct);
            if (ct.IsCancellationRequested || result.Source == SubtitleResolutionSource.Cancelled)
                return;

            if (result.SubtitlePath is not null)
                AttachSubtitleFile(result.SubtitlePath);
            else
                SetStatus(result.StatusMessage);
        }
        catch (OperationCanceledException)
        {
            // Expected when switching videos rapidly or closing
        }
        finally
        {
            if (ReferenceEquals(_subtitleCts, cts))
                _subtitleCts = null;
            cts.Dispose();
        }
    }

    private static bool MatchesLanguageToken(string trackName, string pref)
    {
        var tokens = Regex.Split(trackName.ToLowerInvariant(), @"[^a-z0-9]+")
            .Where(t => t.Length > 0)
            .ToHashSet();

        var p = pref.Trim().ToLowerInvariant();
        if (tokens.Contains(p))
            return true;

        return p switch
        {
            "en" => tokens.Contains("eng") || tokens.Contains("english"),
            "es" => tokens.Contains("spa") || tokens.Contains("spanish") || tokens.Contains("espanol"),
            "fr" => tokens.Contains("fre") || tokens.Contains("fra") || tokens.Contains("french"),
            "de" => tokens.Contains("ger") || tokens.Contains("deu") || tokens.Contains("german"),
            "pt" => tokens.Contains("por") || tokens.Contains("portuguese"),
            _ => false
        };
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
        var dlg = new SubtitleSearchWindow(_openSubtitlesClient, _keylessClient, _settings, _currentFilePath) { Owner = this };
        var result = dlg.ShowDialog();
        if (dlg.UpdatedSettings is not null)
        {
            _settings = dlg.UpdatedSettings;
            ApplySettingsToUi();
            _ = _settingsService.SaveAsync(_settings);
        }
        if (result == true && !string.IsNullOrWhiteSpace(dlg.SelectedSubtitlePath))
            AttachSubtitleFile(dlg.SelectedSubtitlePath);
    }

    partial void OnShortcutsRequested()
    {
        var dlg = new ShortcutsWindow { Owner = this };
        dlg.ShowDialog();
        if (dlg.OpenShortcutsPreferencesRequested)
        {
            var settingsDlg = new SettingsWindow(_settings, initialTabIndex: 1) { Owner = this };
            if (settingsDlg.ShowDialog() == true)
            {
                _settings = settingsDlg.UpdatedSettings;
                ApplySettingsToUi();
                _ = _settingsService.SaveAsync(_settings);
            }
        }
    }
}
