namespace VPVIP.Models;

public enum SubtitleSearchStatus
{
    Success,
    NoResults,
    ApiKeyMissing,
    Unauthorized,
    RateLimited,
    TimedOut,
    Cancelled,
    Error
}

public sealed record SubtitleCandidate(
    int FileId,
    string FileName,
    string Language,
    double DownloadCount,
    bool IsHashMatch);

public sealed record SubtitleSearchOutcome(
    SubtitleSearchStatus Status,
    IReadOnlyList<SubtitleCandidate> Results,
    string? ErrorMessage = null);

public enum SubtitleResolutionSource
{
    None,
    LocalFile,
    OnlineApi,
    ApiKeyMissing,
    Cancelled,
    Error
}

public sealed record SubtitleResolutionResult(
    SubtitleResolutionSource Source,
    string? SubtitlePath,
    string StatusMessage);
