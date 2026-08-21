using System.Text.RegularExpressions;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed partial class VocabularyExtractor
{
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "the", "i", "me", "my", "mine", "you", "your", "yours", "he", "him", "his",
        "she", "her", "hers", "it", "its", "we", "us", "our", "they", "them", "their", "this", "that",
        "these", "those", "am", "is", "are", "was", "were", "be", "been", "being", "do", "does", "did",
        "have", "has", "had", "will", "would", "can", "could", "may", "might", "must", "shall", "should",
        "and", "or", "but", "if", "so", "as", "at", "by", "for", "from", "in", "into", "of", "on", "to",
        "with", "about", "up", "down", "out", "not", "no", "yes", "what", "who", "when", "where", "why",
        "how", "here", "there", "then", "than", "just", "very", "really", "all", "some", "any",
        "someone", "someone's", "somebody", "somebody's"
    };

    private static readonly (string Text, ImportantItemType Type)[] UsefulPhrases =
    [
        ("take for granted", ImportantItemType.Idiom), ("cannot wait to", ImportantItemType.Expression),
        ("make a mistake", ImportantItemType.Expression), ("made a mistake", ImportantItemType.Expression),
        ("figure out", ImportantItemType.PhrasalVerb), ("sneak up on", ImportantItemType.PhrasalVerb),
        ("give up", ImportantItemType.PhrasalVerb), ("find out", ImportantItemType.PhrasalVerb),
        ("look after", ImportantItemType.PhrasalVerb), ("look forward to", ImportantItemType.PhrasalVerb),
        ("get along", ImportantItemType.PhrasalVerb), ("run into", ImportantItemType.PhrasalVerb),
        ("turn out", ImportantItemType.PhrasalVerb), ("come across", ImportantItemType.PhrasalVerb),
        ("make up", ImportantItemType.PhrasalVerb), ("carry on", ImportantItemType.PhrasalVerb),
        ("end up", ImportantItemType.PhrasalVerb), ("point out", ImportantItemType.PhrasalVerb)
    ];

    private static readonly HashSet<string> PriorityWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "oi", "mate", "folks", "reluctant", "confront", "overwhelmed", "cheers", "bloody", "proper", "reckon",
        "awkward", "gorgeous", "stubborn", "ridiculous", "desperate", "eventually", "apparently"
    };

    private static readonly IReadOnlyDictionary<string, string> KnownLevels =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["football"] = "A1", ["level"] = "A2", ["mistake"] = "A2", ["horrible"] = "B1",
            ["mate"] = "B2", ["folks"] = "B2", ["reckon"] = "B2", ["awkward"] = "B2",
            ["gorgeous"] = "B2", ["stubborn"] = "B2", ["ridiculous"] = "B2", ["desperate"] = "B2",
            ["eventually"] = "B2", ["apparently"] = "B2", ["reluctant"] = "C1", ["confront"] = "C1",
            ["overwhelmed"] = "C1", ["terrified"] = "B2", ["embarrassed"] = "B1", ["exhausted"] = "B2",
            ["impressive"] = "B2", ["suspicious"] = "B2", ["fortunate"] = "B2", ["unfortunate"] = "B2",
            ["reasonable"] = "B2", ["obvious"] = "B1", ["entire"] = "B2", ["purpose"] = "B1",
            ["evidence"] = "B2", ["approach"] = "B2", ["attempt"] = "B2", ["recognize"] = "B1",
            ["realize"] = "B1", ["pretend"] = "B1", ["convince"] = "B2", ["deserve"] = "B2",
            ["avoid"] = "B1", ["afford"] = "B1", ["require"] = "B2", ["involve"] = "B2",
            ["suggest"] = "B1", ["suppose"] = "B1", ["manage"] = "B1", ["matter"] = "B1",
            ["unpack"] = "B2", ["bloody"] = "B2", ["proper"] = "B2", ["cheers"] = "B1"
        };

    public IReadOnlyList<(string Text, ImportantItemType Type)> Extract(string subtitle, string userLevel, int maximum = 4)
    {
        var results = new List<(string Text, ImportantItemType Type)>();
        foreach (var phrase in UsefulPhrases)
            if (subtitle.Contains(phrase.Text, StringComparison.OrdinalIgnoreCase))
                results.Add(phrase);

        var minimumRank = LevelRank(userLevel);
        foreach (Match match in WordPattern().Matches(subtitle))
        {
            var word = match.Value.Trim('\'', '’');
            if (word.Length < 2 || StopWords.Contains(word) || results.Any(x => x.Text.Equals(word, StringComparison.OrdinalIgnoreCase))) continue;
            var rank = EstimateRank(word);
            if (rank < minimumRank) continue;
            results.Add((word, word.Equals("oi", StringComparison.OrdinalIgnoreCase) ? ImportantItemType.Expression : ImportantItemType.Word));
            if (results.Count >= maximum) break;
        }

        return results.Take(maximum).ToArray();
    }

    private static int EstimateRank(string word)
    {
        if (KnownLevels.TryGetValue(word, out var level)) return LevelRank(level);
        if (PriorityWords.Contains(word)) return 3;
        return word.Length switch { <= 4 => 1, 5 => 2, <= 7 => 3, <= 9 => 4, _ => 5 };
    }

    private static int LevelRank(string level) => level.ToUpperInvariant() switch
    {
        "A1" => 1, "A2" => 1, "B1" => 2, "B2" => 3, "C1" => 4, "C2" => 5, _ => 3
    };

    [GeneratedRegex(@"[A-Za-z]+(?:['’][A-Za-z]+)?")]
    private static partial Regex WordPattern();
}
