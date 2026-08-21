using System.Text.RegularExpressions;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed partial class MockTranslationService : ITranslationService
{
    public string ProviderVersion => "mock-v1";

    private static readonly Dictionary<string, (string Meaning, ImportantItemType Type)> Dictionary = new(StringComparer.OrdinalIgnoreCase)
    {
        ["reluctant"] = ("مردد، بی‌میل", ImportantItemType.Word),
        ["confront"] = ("مواجه شدن، روبه‌رو شدن", ImportantItemType.Word),
        ["take for granted"] = ("بدیهی فرض کردن، قدر ندانستن", ImportantItemType.Idiom),
        ["sneak up on"] = ("یواشکی نزدیک شدن", ImportantItemType.PhrasalVerb),
        ["figure out"] = ("فهمیدن، حل کردن", ImportantItemType.PhrasalVerb),
        ["overwhelmed"] = ("از پا درآمده، تحت فشار", ImportantItemType.Word)
    };

    public Task<TranslationResult> AnalyzeAsync(string subtitle, string userLevel, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var items = Dictionary.Where(pair => Regex.IsMatch(subtitle, $@"\b{Regex.Escape(pair.Key)}\b", RegexOptions.IgnoreCase))
            .Select(pair => new ImportantItem(pair.Key, pair.Key.ToLowerInvariant(), pair.Value.Meaning, pair.Value.Type)).ToArray();
        var persian = subtitle.Equals("I was reluctant to confront him about it.", StringComparison.OrdinalIgnoreCase)
            ? "تمایلی نداشتم درباره آن با او روبه‌رو شوم."
            : "[ترجمه آزمایشی] " + subtitle;
        return Task.FromResult(new TranslationResult(subtitle, persian, items));
    }
}
