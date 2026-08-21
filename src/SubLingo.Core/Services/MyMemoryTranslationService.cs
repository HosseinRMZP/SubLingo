using System.Net;
using System.Text.Json;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed class MyMemoryTranslationService(HttpClient httpClient, VocabularyExtractor extractor) : ITranslationService
{
    public string ProviderVersion => "mymemory-free:v1";

    public async Task<TranslationResult> AnalyzeAsync(string subtitle, string userLevel, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(subtitle)) return new TranslationResult(string.Empty, string.Empty, []);
        var candidates = extractor.Extract(subtitle, userLevel);
        var sentenceTask = TranslateTextAsync(subtitle, cancellationToken);
        var itemTasks = candidates.Select(async candidate =>
        {
            var meaning = await TranslateTextAsync(candidate.Text, cancellationToken).ConfigureAwait(false);
            return new ImportantItem(candidate.Text, candidate.Text.Trim().ToLowerInvariant(), meaning, candidate.Type);
        }).ToArray();
        await Task.WhenAll(itemTasks).ConfigureAwait(false);
        return new TranslationResult(subtitle, await sentenceTask.ConfigureAwait(false),
            itemTasks.Select(task => task.Result).ToArray());
    }

    public async Task<string> TranslateTextAsync(string text, CancellationToken cancellationToken)
    {
        var uri = new Uri("https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(text) + "&langpair=en|fa");
        using var response = await httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Free translation service returned HTTP {(int)response.StatusCode}.");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var root = json.RootElement;
            if (root.TryGetProperty("responseStatus", out var status) && status.TryGetInt32(out var code) && code >= 400)
                throw new HttpRequestException("Free translation quota is unavailable right now.");
            if (!root.TryGetProperty("responseData", out var data) || !data.TryGetProperty("translatedText", out var translated))
                throw new InvalidDataException("Free translation service returned an invalid response.");
            var value = WebUtility.HtmlDecode(translated.GetString() ?? string.Empty).Trim();
            if (value.Length == 0) throw new InvalidDataException("Free translation service returned an empty translation.");
            return value;
        }
        catch (JsonException ex) { throw new InvalidDataException("Free translation service returned invalid JSON.", ex); }
    }
}
