using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Collections.Concurrent;
using SubLingo.Data;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed class TranslationCacheService(AppDatabase database)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<string, Task<TranslationResult>> _inflight = new(StringComparer.Ordinal);

    public static string CreateKey(string subtitle, string language, string level, string providerVersion)
    {
        var normalized = string.Join(' ', subtitle.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{normalized}\n{language}\n{level}\n{providerVersion}")));
    }

    public async Task<TranslationResult?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        await using var connection = database.OpenConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT ResultJson FROM TranslationCache WHERE CacheKey = $key";
        command.Parameters.AddWithValue("$key", key);
        var json = await command.ExecuteScalarAsync(cancellationToken) as string;
        if (json is null) return null;
        try { return JsonSerializer.Deserialize<TranslationResult>(json, JsonOptions); }
        catch (JsonException) { return null; }
    }

    public async Task PutAsync(string key, TranslationResult result, string providerVersion, CancellationToken cancellationToken = default)
    {
        await using var connection = database.OpenConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO TranslationCache(CacheKey, ResultJson, ProviderVersion, CreatedAt)
            VALUES($key, $json, $provider, $created)
            ON CONFLICT(CacheKey) DO UPDATE SET ResultJson = excluded.ResultJson, ProviderVersion = excluded.ProviderVersion;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$json", JsonSerializer.Serialize(result, JsonOptions));
        command.Parameters.AddWithValue("$provider", providerVersion);
        command.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<TranslationResult> GetOrCreateAsync(
        string key,
        string providerVersion,
        Func<Task<TranslationResult>> factory,
        CancellationToken cancellationToken)
    {
        var cached = await GetAsync(key, cancellationToken).ConfigureAwait(false);
        if (cached is not null) return cached;
        var task = _inflight.GetOrAdd(key, _ => CreateAndStoreAsync(key, providerVersion, factory));
        try { return await task.WaitAsync(cancellationToken).ConfigureAwait(false); }
        finally
        {
            if (task.IsCompleted) _inflight.TryRemove(new KeyValuePair<string, Task<TranslationResult>>(key, task));
        }
    }

    private async Task<TranslationResult> CreateAndStoreAsync(
        string key, string providerVersion, Func<Task<TranslationResult>> factory)
    {
        var result = await factory().ConfigureAwait(false);
        await PutAsync(key, result, providerVersion).ConfigureAwait(false);
        return result;
    }
}
