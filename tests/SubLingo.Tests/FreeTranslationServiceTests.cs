using System.Net;
using System.Text;
using System.Text.Json;
using SubLingo.Services;

namespace SubLingo.Tests;

public sealed class FreeTranslationServiceTests
{
    [Fact]
    public async Task TranslatesSentenceAndProducesStarableItems()
    {
        using var http = new HttpClient(new TranslationHandler());
        var service = new MyMemoryTranslationService(http, new VocabularyExtractor());
        var result = await service.AnalyzeAsync("Oi, mate. This you?", "B2", TestContext.Current.CancellationToken);

        Assert.Equal("اوی، رفیق. این تویی؟", result.PersianTranslation);
        Assert.Contains(result.ImportantItems, item => item.NormalizedText == "oi" && item.Meaning == "اوی");
        Assert.Contains(result.ImportantItems, item => item.NormalizedText == "mate" && item.Meaning == "رفیق");
    }

    [Fact]
    public void ExtractorAvoidsTrivialWordsButNeverLeavesUsefulLineEmpty()
    {
        var extractor = new VocabularyExtractor();
        var items = extractor.Extract("I was reluctant to confront him about it.", "B2");
        Assert.DoesNotContain(items, item => item.Text.Equals("him", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(items, item => item.Text.Equals("reluctant", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(items, item => item.Text.Equals("confront", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class TranslationHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var query = request.RequestUri?.Query ?? string.Empty;
            var q = query.Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => part.Split('=', 2)).First(part => part[0] == "?q")[1];
            var source = Uri.UnescapeDataString(q.Replace('+', ' '));
            var translated = source.ToLowerInvariant() switch
            {
                "oi, mate. this you?" => "اوی، رفیق. این تویی؟",
                "oi" => "اوی",
                "mate" => "رفیق",
                _ => "ترجمه"
            };
            var json = JsonSerializer.Serialize(new { responseData = new { translatedText = translated }, responseStatus = 200 });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}
