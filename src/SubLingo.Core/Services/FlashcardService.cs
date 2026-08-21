using Microsoft.Data.Sqlite;
using SubLingo.Data;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed class FlashcardService(AppDatabase database)
{
    public async Task<long> StarAsync(
        ImportantItem item, TranslationResult translation, MediaInfo media, TimeSpan timestamp,
        CancellationToken cancellationToken = default)
    {
        await using var connection = database.OpenConnection();
        await using var transaction = connection.BeginTransaction();
        var mediaId = await UpsertMediaAsync(connection, transaction, media, cancellationToken);
        var episodeId = media.Type == MediaType.TvShow && media.Season.HasValue && media.Episode.HasValue
            ? await UpsertEpisodeAsync(connection, transaction, mediaId, media.Season.Value, media.Episode.Value, cancellationToken)
            : (long?)null;
        var vocabularyId = await UpsertVocabularyAsync(connection, transaction, item, cancellationToken);

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO VocabularyOccurrences(
                VocabularyItemId, MediaId, EpisodeId, OriginalSubtitle, PersianSubtitle,
                PlaybackMilliseconds, CreatedAt, IsFavorite)
            VALUES($vocabulary, $media, $episode, $original, $persian, $position, $created, 1)
            ON CONFLICT DO UPDATE SET
                IsFavorite = 1,
                PersianSubtitle = excluded.PersianSubtitle,
                OriginalSubtitle = CASE WHEN length(VocabularyOccurrences.OriginalSubtitle) = 0
                    THEN excluded.OriginalSubtitle ELSE VocabularyOccurrences.OriginalSubtitle END;
            """;
        command.Parameters.AddWithValue("$vocabulary", vocabularyId);
        command.Parameters.AddWithValue("$media", mediaId);
        command.Parameters.AddWithValue("$episode", (object?)episodeId ?? DBNull.Value);
        command.Parameters.AddWithValue("$original", translation.OriginalText);
        command.Parameters.AddWithValue("$persian", translation.PersianTranslation);
        command.Parameters.AddWithValue("$position", (long)timestamp.TotalMilliseconds);
        command.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        command.CommandText = "SELECT Id FROM VocabularyOccurrences WHERE VocabularyItemId=$vocabulary AND MediaId=$media AND EpisodeId IS $episode";
        var occurrenceId = (long)(await command.ExecuteScalarAsync(cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);
        return occurrenceId;
    }

    public async Task<long> SaveMediaAsync(MediaInfo media, CancellationToken cancellationToken = default)
    {
        await using var connection = database.OpenConnection();
        await using var transaction = connection.BeginTransaction();
        var mediaId = await UpsertMediaAsync(connection, transaction, media, cancellationToken);
        if (media.Type == MediaType.TvShow && media.Season.HasValue && media.Episode.HasValue)
            await UpsertEpisodeAsync(connection, transaction, mediaId, media.Season.Value, media.Episode.Value, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mediaId;
    }

    public async Task UnstarAsync(long occurrenceId, CancellationToken cancellationToken = default)
    {
        await using var connection = database.OpenConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE VocabularyOccurrences SET IsFavorite = 0 WHERE Id = $id";
        command.Parameters.AddWithValue("$id", occurrenceId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task DeleteAsync(long occurrenceId, CancellationToken cancellationToken = default)
    {
        await using var connection = database.OpenConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM VocabularyOccurrences WHERE Id = $id";
        command.Parameters.AddWithValue("$id", occurrenceId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task UpdateMeaningAsync(long occurrenceId, string meaning, CancellationToken cancellationToken = default)
    {
        await using var connection = database.OpenConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE VocabularyItems SET PersianMeaning=$meaning WHERE Id=(
                SELECT VocabularyItemId FROM VocabularyOccurrences WHERE Id=$id);
            """;
        command.Parameters.AddWithValue("$meaning", meaning.Trim());
        command.Parameters.AddWithValue("$id", occurrenceId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Flashcard>> SearchAsync(string? query = null, long? mediaId = null,
        int? season = null, int? episode = null, bool favoritesOnly = true, CancellationToken cancellationToken = default)
    {
        await using var connection = database.OpenConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT o.Id, v.DisplayText, v.NormalizedText, v.PersianMeaning, v.ItemType,
                   o.OriginalSubtitle, o.PersianSubtitle, o.CreatedAt, o.MediaId,
                   e.Season, e.Episode, o.PlaybackMilliseconds, o.IsFavorite, m.Title
            FROM VocabularyOccurrences o
            JOIN VocabularyItems v ON v.Id=o.VocabularyItemId
            JOIN Media m ON m.Id=o.MediaId
            LEFT JOIN Episodes e ON e.Id=o.EpisodeId
            WHERE ($favorites=0 OR o.IsFavorite=1)
              AND ($media IS NULL OR o.MediaId=$media)
              AND ($season IS NULL OR e.Season=$season)
              AND ($episode IS NULL OR e.Episode=$episode)
              AND ($query='' OR v.DisplayText LIKE '%' || $query || '%' OR v.PersianMeaning LIKE '%' || $query || '%')
            ORDER BY m.Title, e.Season, e.Episode, o.CreatedAt DESC;
            """;
        command.Parameters.AddWithValue("$favorites", favoritesOnly ? 1 : 0);
        command.Parameters.AddWithValue("$media", (object?)mediaId ?? DBNull.Value);
        command.Parameters.AddWithValue("$season", (object?)season ?? DBNull.Value);
        command.Parameters.AddWithValue("$episode", (object?)episode ?? DBNull.Value);
        command.Parameters.AddWithValue("$query", query?.Trim() ?? string.Empty);
        var results = new List<Flashcard>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            results.Add(new Flashcard(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                (ImportantItemType)reader.GetInt32(4), reader.GetString(5), reader.GetString(6),
                DateTimeOffset.Parse(reader.GetString(7)), reader.GetInt64(8), reader.IsDBNull(9) ? null : reader.GetInt32(9),
                reader.IsDBNull(10) ? null : reader.GetInt32(10), TimeSpan.FromMilliseconds(reader.GetInt64(11)),
                reader.GetBoolean(12), reader.GetString(13)));
        return results;
    }

    public async Task<IReadOnlyList<LibraryGroup>> GetGroupsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = database.OpenConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.Id, m.Title, m.MediaType, e.Season, e.Episode, COUNT(o.Id)
            FROM Media m JOIN VocabularyOccurrences o ON o.MediaId=m.Id AND o.IsFavorite=1
            LEFT JOIN Episodes e ON e.Id=o.EpisodeId
            GROUP BY m.Id, e.Season, e.Episode ORDER BY m.MediaType DESC, m.Title, e.Season, e.Episode;
            """;
        var results = new List<LibraryGroup>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            results.Add(new LibraryGroup(reader.GetInt64(0), reader.GetString(1), (MediaType)reader.GetInt32(2),
                reader.IsDBNull(3) ? null : reader.GetInt32(3), reader.IsDBNull(4) ? null : reader.GetInt32(4), reader.GetInt32(5)));
        return results;
    }

    private static async Task<long> UpsertMediaAsync(SqliteConnection connection, SqliteTransaction transaction, MediaInfo media, CancellationToken ct)
    {
        var identity = media.Type == MediaType.Movie ? $"movie:{media.Title}:{media.Year}" : $"tv:{media.Title}";
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Media(IdentityKey,Title,MediaType,Year,FilePath,UpdatedAt)
            VALUES($key,$title,$type,$year,$path,$updated)
            ON CONFLICT(IdentityKey) DO UPDATE SET Title=excluded.Title, MediaType=excluded.MediaType,
                Year=excluded.Year, FilePath=COALESCE(excluded.FilePath,Media.FilePath), UpdatedAt=excluded.UpdatedAt;
            SELECT Id FROM Media WHERE IdentityKey=$key;
            """;
        command.Parameters.AddWithValue("$key", identity.ToLowerInvariant());
        command.Parameters.AddWithValue("$title", media.Title);
        command.Parameters.AddWithValue("$type", (int)media.Type);
        command.Parameters.AddWithValue("$year", (object?)media.Year ?? DBNull.Value);
        command.Parameters.AddWithValue("$path", (object?)media.FilePath ?? DBNull.Value);
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        return (long)(await command.ExecuteScalarAsync(ct))!;
    }

    private static async Task<long> UpsertEpisodeAsync(SqliteConnection connection, SqliteTransaction transaction, long mediaId, int season, int episode, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Episodes(MediaId,Season,Episode) VALUES($media,$season,$episode)
            ON CONFLICT(MediaId,Season,Episode) DO NOTHING;
            SELECT Id FROM Episodes WHERE MediaId=$media AND Season=$season AND Episode=$episode;
            """;
        command.Parameters.AddWithValue("$media", mediaId);
        command.Parameters.AddWithValue("$season", season);
        command.Parameters.AddWithValue("$episode", episode);
        return (long)(await command.ExecuteScalarAsync(ct))!;
    }

    private static async Task<long> UpsertVocabularyAsync(SqliteConnection connection, SqliteTransaction transaction, ImportantItem item, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO VocabularyItems(NormalizedText,DisplayText,PersianMeaning,ItemType)
            VALUES($normalized,$display,$meaning,$type)
            ON CONFLICT(NormalizedText) DO UPDATE SET DisplayText=excluded.DisplayText,
                PersianMeaning=excluded.PersianMeaning, ItemType=excluded.ItemType;
            SELECT Id FROM VocabularyItems WHERE NormalizedText=$normalized COLLATE NOCASE;
            """;
        command.Parameters.AddWithValue("$normalized", item.NormalizedText.Trim().ToLowerInvariant());
        command.Parameters.AddWithValue("$display", item.Text.Trim());
        command.Parameters.AddWithValue("$meaning", item.Meaning.Trim());
        command.Parameters.AddWithValue("$type", (int)item.Type);
        return (long)(await command.ExecuteScalarAsync(ct))!;
    }
}
