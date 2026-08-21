using System.Net;
using System.Text;
using SubLingo.Services;

namespace SubLingo.Tests;

public sealed class SmartDictionaryTests
{
    [Fact]
    public void UsesLemmasForInflectedWords()
    {
        var dictionary = new SmartDictionary();

        Assert.True(dictionary.TryGetMeaning("mistakes", out var meaning));
        Assert.Equal("اشتباه", meaning);
    }

    [Fact]
    public void B2ExtractionKeepsFolksAndRejectsBasicFootball()
    {
        var items = new VocabularyExtractor().Extract("You folks call football at any level.", "B2");

        Assert.Contains(items, item => item.Text.Equals("folks", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(items, item => item.Text.Equals("football", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task UsesLocalMeaningWithoutSendingTheWordOnline()
    {
        var handler = new CountingHandler();
        using var http = new HttpClient(handler);
        var extractor = new VocabularyExtractor();
        var service = new SmartDictionaryTranslationService(
            new MyMemoryTranslationService(http, extractor), extractor, new SmartDictionary());

        var result = await service.AnalyzeAsync("You folks call football at any level.", "B2", TestContext.Current.CancellationToken);

        var item = Assert.Single(result.ImportantItems);
        Assert.Equal("folks", item.NormalizedText);
        Assert.Equal("مردم؛ دوستان؛ بچه‌ها", item.Meaning);
        Assert.Equal(1, handler.RequestCount);
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"responseStatus\":200,\"responseData\":{\"translatedText\":\"شما مردم در هر سطحی به آن فوتبال می‌گویید.\"}}", Encoding.UTF8, "application/json")
            });
        }
    }
}
