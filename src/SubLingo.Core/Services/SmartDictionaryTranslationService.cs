using SubLingo.Models;

namespace SubLingo.Services;

public sealed class SmartDictionaryTranslationService(
    MyMemoryTranslationService onlineTranslator,
    VocabularyExtractor extractor,
    SmartDictionary dictionary) : ITranslationService
{
    public string ProviderVersion => "smart-dictionary-fa:v1";

    public async Task<TranslationResult> AnalyzeAsync(string subtitle, string userLevel, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(subtitle)) return new TranslationResult(string.Empty, string.Empty, []);
        var candidates = extractor.Extract(subtitle, userLevel, 5);
        var sentenceTask = TryTranslateAsync(subtitle, "ترجمهٔ جمله به اتصال اینترنت نیاز دارد.", cancellationToken);
        var items = await Task.WhenAll(candidates.Select(async candidate =>
        {
            var meaning = dictionary.TryGetMeaning(candidate.Text, out var local)
                ? local
                : await TryTranslateAsync(candidate.Text, "معنی یافت نشد", cancellationToken).ConfigureAwait(false);
            return new ImportantItem(candidate.Text, SmartDictionary.Normalize(candidate.Text), meaning, candidate.Type);
        })).ConfigureAwait(false);
        return new TranslationResult(subtitle, await sentenceTask.ConfigureAwait(false), items);
    }

    private async Task<string> TryTranslateAsync(string text, string fallback, CancellationToken cancellationToken)
    {
        try { return await onlineTranslator.TranslateTextAsync(text, cancellationToken).ConfigureAwait(false); }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or TaskCanceledException) { return fallback; }
    }
}
