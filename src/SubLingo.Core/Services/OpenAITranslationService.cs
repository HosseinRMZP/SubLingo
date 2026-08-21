using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed class OpenAITranslationService(HttpClient httpClient, string apiKey, string model) : ITranslationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    public string ProviderVersion => $"openai:{model}:{TranslationPrompt.Version}";

    public async Task<TranslationResult> AnalyzeAsync(string subtitle, string userLevel, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("OpenAI API key is not configured.");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(new
        {
            model,
            instructions = TranslationPrompt.System,
            input = $"Learner level: {userLevel}\nSubtitle: {subtitle}",
            text = new
            {
                format = new
                {
                    type = "json_schema",
                    name = "subtitle_analysis",
                    strict = true,
                    schema = new
                    {
                        type = "object",
                        properties = new
                        {
                            originalText = new { type = "string" },
                            persianTranslation = new { type = "string" },
                            importantItems = new
                            {
                                type = "array",
                                items = new
                                {
                                    type = "object",
                                    properties = new
                                    {
                                        text = new { type = "string" }, normalizedText = new { type = "string" },
                                        meaning = new { type = "string" }, type = new { type = "string", @enum = new[] { "Word", "PhrasalVerb", "Idiom", "Expression" } },
                                        optionalExplanation = new { type = new[] { "string", "null" } }
                                    },
                                    required = new[] { "text", "normalizedText", "meaning", "type", "optionalExplanation" },
                                    additionalProperties = false
                                }
                            }
                        },
                        required = new[] { "originalText", "persianTranslation", "importantItems" },
                        additionalProperties = false
                    }
                }
            }
        });
        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Translation service returned HTTP {(int)response.StatusCode}.");
        try
        {
            using var envelope = JsonDocument.Parse(body);
            var outputText = ExtractOutputText(envelope.RootElement)
                ?? throw new JsonException("The response did not contain output text.");
            return JsonSerializer.Deserialize<TranslationResult>(outputText, JsonOptions)
                ?? throw new JsonException("The translation response was empty.");
        }
        catch (JsonException ex) { throw new InvalidDataException("Translation service returned invalid JSON.", ex); }
    }

    private static string? ExtractOutputText(JsonElement root)
    {
        if (root.TryGetProperty("output_text", out var direct) && direct.ValueKind == JsonValueKind.String) return direct.GetString();
        if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array) return null;
        foreach (var item in output.EnumerateArray())
            if (item.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
                foreach (var part in content.EnumerateArray())
                    if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String) return text.GetString();
        return null;
    }
}
