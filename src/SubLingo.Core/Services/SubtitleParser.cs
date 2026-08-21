using System.Net;
using System.Text.RegularExpressions;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed partial class SubtitleParser
{
    public async Task<IReadOnlyList<SubtitleCue>> ParseFileAsync(string path, CancellationToken cancellationToken = default)
    {
        var content = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        return Parse(content);
    }

    public IReadOnlyList<SubtitleCue> Parse(string content)
    {
        content = content.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('\uFEFF');
        var cues = new List<SubtitleCue>();
        foreach (var block in Regex.Split(content, @"\n{2,}"))
        {
            var lines = block.Split('\n');
            if (lines.Length < 2) continue;
            var timeLineIndex = TimePattern().IsMatch(lines[0]) ? 0 : 1;
            if (timeLineIndex >= lines.Length || !TryParseTimeLine(lines[timeLineIndex], out var start, out var end)) continue;
            var text = Normalize(string.Join(' ', lines.Skip(timeLineIndex + 1).Where(l => !string.IsNullOrWhiteSpace(l))));
            if (text.Length == 0) continue;
            var id = timeLineIndex == 1 && int.TryParse(lines[0].Trim(), out var parsedId) ? parsedId : cues.Count + 1;
            cues.Add(new SubtitleCue(id, start, end, text));
        }
        return cues.OrderBy(c => c.Start).ToArray();
    }

    private static bool TryParseTimeLine(string line, out TimeSpan start, out TimeSpan end)
    {
        start = end = default;
        var match = TimePattern().Match(line);
        return match.Success && TryParseTimestamp(match.Groups["start"].Value, out start)
            && TryParseTimestamp(match.Groups["end"].Value, out end);
    }

    private static bool TryParseTimestamp(string value, out TimeSpan result)
    {
        result = default;
        var parts = Regex.Split(value.Trim(), "[:,.]");
        return parts.Length == 4 && int.TryParse(parts[0], out var h) && int.TryParse(parts[1], out var m)
            && int.TryParse(parts[2], out var s) && int.TryParse(parts[3].PadRight(3, '0')[..3], out var ms)
            && (result = new TimeSpan(0, h, m, s, ms)) >= TimeSpan.Zero;
    }

    private static string Normalize(string value) =>
        Regex.Replace(WebUtility.HtmlDecode(HtmlTagPattern().Replace(value, string.Empty)), @"\s+", " ").Trim();

    [GeneratedRegex(@"(?<start>\d{1,2}:\d{2}:\d{2}[,.]\d{1,3})\s*-->\s*(?<end>\d{1,2}:\d{2}:\d{2}[,.]\d{1,3})")]
    private static partial Regex TimePattern();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex HtmlTagPattern();
}
