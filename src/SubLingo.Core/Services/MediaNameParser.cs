using System.Text.RegularExpressions;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed partial class MediaNameParser
{
    private static readonly HashSet<string> ReleaseTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "480p", "720p", "1080p", "2160p", "uhd", "web", "web-dl", "webdl", "webrip",
        "bluray", "brrip", "x264", "x265", "h264", "h265", "hevc", "hdr", "aac", "ddp",
        "dts", "rarbg", "yts", "remux", "proper", "repack"
    };

    public MediaInfo Parse(string pathOrFileName)
    {
        var fileName = Path.GetFileNameWithoutExtension(pathOrFileName);
        var episode = EpisodePattern().Match(fileName);
        if (episode.Success)
        {
            var title = CleanTitle(fileName[..episode.Index]);
            return new MediaInfo(title, MediaType.TvShow,
                int.Parse(episode.Groups["season"].Value),
                int.Parse(episode.Groups["episode"].Value), FilePath: pathOrFileName);
        }

        var altEpisode = AlternateEpisodePattern().Match(fileName);
        if (altEpisode.Success)
        {
            var title = CleanTitle(fileName[..altEpisode.Index]);
            return new MediaInfo(title, MediaType.TvShow,
                int.Parse(altEpisode.Groups["season"].Value),
                int.Parse(altEpisode.Groups["episode"].Value), FilePath: pathOrFileName);
        }

        var year = YearPattern().Match(fileName);
        if (year.Success)
            return new MediaInfo(CleanTitle(fileName[..year.Index]), MediaType.Movie,
                Year: int.Parse(year.Groups["year"].Value), FilePath: pathOrFileName);

        return new MediaInfo(CleanTitle(RemoveReleaseSuffix(fileName)), MediaType.Unknown, FilePath: pathOrFileName);
    }

    private static string CleanTitle(string value) =>
        Regex.Replace(value.Replace('.', ' ').Replace('_', ' ').Trim(' ', '-', '[', ']'), @"\s+", " ");

    private static string RemoveReleaseSuffix(string value)
    {
        var parts = Regex.Split(value, @"[. _]+");
        var index = Array.FindIndex(parts, p => ReleaseTokens.Contains(p));
        return index < 0 ? value : string.Join(' ', parts[..index]);
    }

    [GeneratedRegex(@"(?i)(?:^|[. _-])S(?<season>\d{1,2})E(?<episode>\d{1,3})(?:[. _-]|$)")]
    private static partial Regex EpisodePattern();

    [GeneratedRegex(@"(?i)(?:^|[. _-])(?<season>\d{1,2})x(?<episode>\d{1,3})(?:[. _-]|$)")]
    private static partial Regex AlternateEpisodePattern();

    [GeneratedRegex(@"(?:^|[. _-])(?<year>(?:19|20)\d{2})(?:[. _-]|$)")]
    private static partial Regex YearPattern();
}
