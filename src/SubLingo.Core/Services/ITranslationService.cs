using SubLingo.Models;

namespace SubLingo.Services;

public interface ITranslationService
{
    string ProviderVersion { get; }
    Task<TranslationResult> AnalyzeAsync(string subtitle, string userLevel, CancellationToken cancellationToken);
}

public sealed class CachedTranslationService(ITranslationService inner, TranslationCacheService cache) : ITranslationService
{
    public string ProviderVersion => inner.ProviderVersion;

    public async Task<TranslationResult> AnalyzeAsync(string subtitle, string userLevel, CancellationToken cancellationToken)
    {
        var key = TranslationCacheService.CreateKey(subtitle, "fa", userLevel, ProviderVersion);
        return await cache.GetOrCreateAsync(key, ProviderVersion,
            () => inner.AnalyzeAsync(subtitle, userLevel, cancellationToken), cancellationToken);
    }
}
