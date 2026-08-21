using System.Net.Http.Json;
using System.Text.Json;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed class OllamaTranslationService(
    HttpClient httpClient,
    string endpoint,
    string model,
    VocabularyExtractor extractor) : ITranslationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string ProviderVersion => $"ollama:{model}:subtitle-fa-v2";

    public async Task WarmUpAsync(CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(endpoint.TrimEnd('/') + "/api/generate", UriKind.Absolute, out var uri))
            throw new InvalidOperationException("Ollama endpoint is invalid.");
        using var response = await httpClient.PostAsJsonAsync(uri, new
        {
            model,
            prompt = string.Empty,
            stream = false,
            keep_alive = "15m"
        }, JsonOptions, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(response.StatusCode == System.Net.HttpStatusCode.NotFound
                ? $"Ollama model '{model}' is not installed."
                : $"Ollama warm-up returned HTTP {(int)response.StatusCode}.");
    }

    public async Task<TranslationResult> AnalyzeAsync(string subtitle, string userLevel, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(subtitle)) return new TranslationResult(string.Empty, string.Empty, []);
        var candidates = extractor.Extract(subtitle, userLevel, 4);
        var sourceLines = new[] { subtitle }.Concat(candidates.Select(item => item.Text)).ToArray();
        var prompt = BuildPrompt(sourceLines.Length) + string.Join('\n', sourceLines);
        var translatedLines = await GenerateAsync(prompt, cancellationToken).ConfigureAwait(false);
        var lines = translatedLines.Replace("\r\n", "\n").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(RemoveListPrefix).ToArray();
        if (lines.Length == 0) throw new InvalidDataException("Ollama returned an empty translation.");

        var items = new List<ImportantItem>();
        for (var index = 0; index < candidates.Count; index++)
        {
            var meaning = index + 1 < lines.Length ? lines[index + 1] : "معنی در متن";
            items.Add(new ImportantItem(candidates[index].Text, candidates[index].Text.Trim().ToLowerInvariant(), meaning, candidates[index].Type));
        }
        return new TranslationResult(subtitle, lines[0], items);
    }

    private async Task<string> GenerateAsync(string prompt, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(endpoint.TrimEnd('/') + "/api/chat", UriKind.Absolute, out var uri))
            throw new InvalidOperationException("Ollama endpoint is invalid.");
        using var response = await httpClient.PostAsJsonAsync(uri, new
        {
            model,
            stream = false,
            keep_alive = "15m",
            options = new { temperature = 0.1, num_predict = 180 },
            messages = new[] { new { role = "user", content = prompt } }
        }, JsonOptions, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(response.StatusCode == System.Net.HttpStatusCode.NotFound
                ? $"Ollama model '{model}' is not installed."
                : $"Ollama returned HTTP {(int)response.StatusCode}.");
        try
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.GetProperty("message").GetProperty("content").GetString()
                ?? throw new JsonException("Missing Ollama message content.");
        }
        catch (JsonException ex) { throw new InvalidDataException("Ollama returned invalid JSON.", ex); }
    }

    private static string BuildPrompt(int lineCount) => $"""
        You are a professional English (en) to Persian (fa-IR) subtitle translator.
        Translate every source line below into natural conversational Persian.
        Understand contractions, slang, phrasal verbs and idioms by meaning, never word-for-word.
        The first line is the full subtitle. Remaining lines are vocabulary items; translate them with the concise meaning they have in the first line.
        Preserve order and output exactly {lineCount} Persian lines, one per source line, without numbering, labels, explanations, or commentary.

        """;

    private static string RemoveListPrefix(string value)
    {
        var trimmed = value.Trim();
        var separator = trimmed.IndexOfAny(['.', ')', ':']);
        return separator is > 0 and < 4 && trimmed[..separator].All(char.IsDigit)
            ? trimmed[(separator + 1)..].Trim() : trimmed.TrimStart('-', '•', ' ');
    }
}
