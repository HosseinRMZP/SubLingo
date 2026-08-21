using Microsoft.Data.Sqlite;
using SubLingo.Infrastructure;

namespace SubLingo.Data;

public sealed class AppDatabase(AppPaths paths)
{
    public SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = paths.DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = ON; PRAGMA journal_mode = WAL; PRAGMA busy_timeout = 5000;";
        command.ExecuteNonQuery();
        return connection;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = OpenConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = Schema;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS SchemaVersion (Version INTEGER NOT NULL);
        INSERT INTO SchemaVersion(Version) SELECT 1 WHERE NOT EXISTS (SELECT 1 FROM SchemaVersion);

        CREATE TABLE IF NOT EXISTS Media (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            IdentityKey TEXT NOT NULL UNIQUE,
            Title TEXT NOT NULL,
            MediaType INTEGER NOT NULL,
            Year INTEGER NULL,
            FilePath TEXT NULL,
            UpdatedAt TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS Episodes (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            MediaId INTEGER NOT NULL REFERENCES Media(Id) ON DELETE CASCADE,
            Season INTEGER NOT NULL,
            Episode INTEGER NOT NULL,
            UNIQUE(MediaId, Season, Episode)
        );
        CREATE TABLE IF NOT EXISTS VocabularyItems (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            NormalizedText TEXT NOT NULL COLLATE NOCASE UNIQUE,
            DisplayText TEXT NOT NULL,
            PersianMeaning TEXT NOT NULL,
            ItemType INTEGER NOT NULL,
            EaseFactor REAL NULL,
            IntervalDays INTEGER NULL,
            ReviewCount INTEGER NULL,
            LastReviewedAt TEXT NULL,
            NextReviewAt TEXT NULL
        );
        CREATE TABLE IF NOT EXISTS VocabularyOccurrences (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            VocabularyItemId INTEGER NOT NULL REFERENCES VocabularyItems(Id) ON DELETE CASCADE,
            MediaId INTEGER NOT NULL REFERENCES Media(Id) ON DELETE CASCADE,
            EpisodeId INTEGER NULL REFERENCES Episodes(Id) ON DELETE CASCADE,
            OriginalSubtitle TEXT NOT NULL,
            PersianSubtitle TEXT NOT NULL,
            PlaybackMilliseconds INTEGER NOT NULL,
            CreatedAt TEXT NOT NULL,
            IsFavorite INTEGER NOT NULL DEFAULT 1,
            UNIQUE(VocabularyItemId, MediaId, EpisodeId)
        );
        CREATE INDEX IF NOT EXISTS IX_Occurrence_MediaEpisode ON VocabularyOccurrences(MediaId, EpisodeId);
        CREATE UNIQUE INDEX IF NOT EXISTS UX_Occurrence_NoDuplicate
            ON VocabularyOccurrences(VocabularyItemId, MediaId, IFNULL(EpisodeId, 0));
        CREATE TABLE IF NOT EXISTS TranslationCache (
            CacheKey TEXT PRIMARY KEY,
            ResultJson TEXT NOT NULL,
            ProviderVersion TEXT NOT NULL,
            CreatedAt TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS Settings (
            Key TEXT PRIMARY KEY,
            Value TEXT NOT NULL,
            UpdatedAt TEXT NOT NULL
        );
        """;
}
