using System.Net;
using System.Text;
using SubLingo.Services;

namespace SubLingo.Tests;

public sealed class OllamaTranslationServiceTests
{
    [Fact]
    public async Task ParsesLocalTranslationAndContextualItemMeanings()
    {
        using var http = new HttpClient(new OllamaHandler());
        var service = new OllamaTranslationService(http, "http://127.0.0.1:11434", "translategemma:4b", new VocabularyExtractor());
        var result = await service.AnalyzeAsync("Oi, mate. This you?", "B2", TestContext.Current.CancellationToken);

        Assert.Equal("اوه، رفیق. خودتی؟", result.PersianTranslation);
        Assert.Contains(result.ImportantItems, item => item.NormalizedText == "oi" && item.Meaning == "اوه");
        Assert.Contains(result.ImportantItems, item => item.NormalizedText == "mate" && item.Meaning == "رفیق");
    }

    [Fact]
    public void RecognizesCannotWaitAsExpression()
    {
        var items = new VocabularyExtractor().Extract("I cannot wait to unpack it.", "B2");
        Assert.Contains(items, item => item.Text == "cannot wait to" && item.Type == SubLingo.Models.ImportantItemType.Expression);
    }

    [Fact]
    public void KeepsShortConversationalVocabularySuchAsFolks()
    {
        var items = new VocabularyExtractor().Extract("You folks call football at any level.", "B2");
        Assert.Contains(items, item => item.Text.Equals("folks", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class OllamaHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"message\":{\"role\":\"assistant\",\"content\":\"اوه، رفیق. خودتی؟\\nاوه\\nرفیق\"}}", Encoding.UTF8, "application/json")
            });
    }
}
