using System.ComponentModel;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SubLingo.Data;
using SubLingo.Infrastructure;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed class SettingsService(AppDatabase database)
{
    private const string SettingsKey = "AppSettings";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = database.OpenConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM Settings WHERE Key = $key";
        command.Parameters.AddWithValue("$key", SettingsKey);
        var value = await command.ExecuteScalarAsync(cancellationToken) as string;
        if (string.IsNullOrWhiteSpace(value)) return new AppSettings();
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(value, JsonOptions) ?? new AppSettings();
            settings.ApiKey = SecretProtector.Unprotect(settings.ApiKey);
            return settings;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or Win32Exception)
        {
            return new AppSettings();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var copy = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings, JsonOptions), JsonOptions)!;
        copy.ApiKey = SecretProtector.Protect(copy.ApiKey);
        var json = JsonSerializer.Serialize(copy, JsonOptions);
        await using var connection = database.OpenConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Settings(Key, Value, UpdatedAt) VALUES($key, $value, $updated)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value, UpdatedAt = excluded.UpdatedAt;
            """;
        command.Parameters.AddWithValue("$key", SettingsKey);
        command.Parameters.AddWithValue("$value", json);
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
