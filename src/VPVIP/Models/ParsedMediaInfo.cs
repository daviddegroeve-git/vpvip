namespace VPVIP.Models;

public sealed record ParsedMediaInfo(
    string Title,
    int? Year,
    int? Season,
    int? Episode,
    bool IsEpisode);
