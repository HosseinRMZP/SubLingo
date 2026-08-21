using SubLingo.Models;

namespace SubLingo.Services;

public sealed class SubtitleService(SubtitleParser parser)
{
    private IReadOnlyList<SubtitleCue> _cues = [];
    public string? CurrentPath { get; private set; }

    public async Task LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        _cues = await parser.ParseFileAsync(path, cancellationToken);
        CurrentPath = path;
    }

    public SubtitleCue? FindAt(TimeSpan position)
    {
        var low = 0;
        var high = _cues.Count - 1;
        while (low <= high)
        {
            var mid = low + ((high - low) / 2);
            var cue = _cues[mid];
            if (position < cue.Start) high = mid - 1;
            else if (position > cue.End) low = mid + 1;
            else return cue;
        }
        return null;
    }

    public IReadOnlyList<SubtitleCue> GetUpcoming(TimeSpan position, int count)
    {
        if (count <= 0 || _cues.Count == 0) return [];
        var low = 0;
        var high = _cues.Count;
        while (low < high)
        {
            var mid = low + ((high - low) / 2);
            if (_cues[mid].End < position) low = mid + 1;
            else high = mid;
        }
        return _cues.Skip(low).Take(count).ToArray();
    }

    public IReadOnlyList<string> FindCandidates(string mediaPath)
    {
        var directory = Path.GetDirectoryName(mediaPath);
        if (directory is null || !Directory.Exists(directory)) return [];
        var stem = Path.GetFileNameWithoutExtension(mediaPath);
        var parsed = new MediaNameParser().Parse(mediaPath);
        return Directory.EnumerateFiles(directory, "*.srt")
            .Select(path => new { Path = path, Score = Score(Path.GetFileNameWithoutExtension(path), stem, parsed) })
            .Where(x => x.Score > 0).OrderByDescending(x => x.Score).Select(x => x.Path).ToArray();
    }

    private static int Score(string subtitleStem, string mediaStem, MediaInfo media)
    {
        if (subtitleStem.Equals(mediaStem, StringComparison.OrdinalIgnoreCase)) return 100;
        if (subtitleStem.StartsWith(mediaStem + ".", StringComparison.OrdinalIgnoreCase)) return 95;
        var normalized = subtitleStem.Replace('.', ' ').Replace('_', ' ');
        var score = normalized.Contains(media.Title, StringComparison.OrdinalIgnoreCase) ? 40 : 0;
        if (media.Season is int s && media.Episode is int e &&
            (normalized.Contains($"S{s:00}E{e:00}", StringComparison.OrdinalIgnoreCase) || normalized.Contains($"{s}x{e:00}", StringComparison.OrdinalIgnoreCase))) score += 40;
        if (normalized.Contains(" en", StringComparison.OrdinalIgnoreCase) || normalized.Contains("english", StringComparison.OrdinalIgnoreCase)) score += 10;
        return score;
    }
}
