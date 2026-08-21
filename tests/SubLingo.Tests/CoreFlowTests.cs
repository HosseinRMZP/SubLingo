using SubLingo.Data;
using SubLingo.Infrastructure;
using SubLingo.Models;
using SubLingo.Services;

namespace SubLingo.Tests;

public sealed class CoreFlowTests
{
    [Fact]
    public async Task TranslationCanBeStarredPersistedAndDeduplicated()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var directory = Path.Combine(Path.GetTempPath(), "SubLingoTests", Guid.NewGuid().ToString("N"));
        try
        {
            var database = new AppDatabase(new AppPaths(directory));
            await database.InitializeAsync(cancellationToken);
            var media = new MediaNameParser().Parse("Ted.Lasso.S02E05.1080p.WEB-DL.mkv");
            var translation = await new MockTranslationService().AnalyzeAsync("I was reluctant to confront him about it.", "B2", cancellationToken);
            var item = Assert.Single(translation.ImportantItems, i => i.NormalizedText == "reluctant");
            var service = new FlashcardService(database);

            var first = await service.StarAsync(item, translation, media, TimeSpan.FromMinutes(12) + TimeSpan.FromSeconds(16), cancellationToken);
            var duplicate = await service.StarAsync(item, translation, media, TimeSpan.FromMinutes(13), cancellationToken);
            var cards = await service.SearchAsync(cancellationToken: cancellationToken);

            Assert.Equal(first, duplicate);
            var card = Assert.Single(cards);
            Assert.Equal("Ted Lasso", card.MediaTitle);
            Assert.Equal(2, card.Season);
            Assert.Equal(5, card.Episode);
            Assert.Equal("I was reluctant to confront him about it.", card.OriginalSubtitle);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task TranslationCacheSeparatesLevels()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var directory = Path.Combine(Path.GetTempPath(), "SubLingoTests", Guid.NewGuid().ToString("N"));
        try
        {
            var database = new AppDatabase(new AppPaths(directory)); await database.InitializeAsync(cancellationToken);
            var cache = new TranslationCacheService(database);
            var result = new TranslationResult("Hello", "سلام", []);
            var b2 = TranslationCacheService.CreateKey("Hello", "fa", "B2", "mock-v1");
            var c1 = TranslationCacheService.CreateKey("Hello", "fa", "C1", "mock-v1");
            await cache.PutAsync(b2, result, "mock-v1", cancellationToken);
            Assert.Equal("سلام", (await cache.GetAsync(b2, cancellationToken))?.PersianTranslation);
            Assert.Null(await cache.GetAsync(c1, cancellationToken));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}
