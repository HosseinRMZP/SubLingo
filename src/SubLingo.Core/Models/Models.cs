namespace SubLingo.Models;

public sealed record SubtitleCue(int Id, TimeSpan Start, TimeSpan End, string Text);

public enum MediaType { Unknown, TvShow, Movie }

public sealed record MediaInfo(
    string Title,
    MediaType Type,
    int? Season = null,
    int? Episode = null,
    int? Year = null,
    string? FilePath = null);

public enum ImportantItemType { Word, PhrasalVerb, Idiom, Expression }

public sealed record ImportantItem(
    string Text,
    string NormalizedText,
    string Meaning,
    ImportantItemType Type,
    string? OptionalExplanation = null,
    bool IsStarred = false);

public sealed record TranslationResult(
    string OriginalText,
    string PersianTranslation,
    IReadOnlyList<ImportantItem> ImportantItems);

public enum PlaybackState { Disconnected, Playing, Paused, Stopped }

public sealed record VlcStatus(
    bool IsConnected,
    PlaybackState State,
    TimeSpan Position,
    string? MediaPath,
    string? DisplayName,
    string? Error = null);

public sealed class Flashcard(
    long id, string wordOrExpression, string normalizedText, string persianMeaning, ImportantItemType type,
    string originalSubtitle, string persianSubtitle, DateTimeOffset createdAt, long mediaId,
    int? season, int? episode, TimeSpan playbackTimestamp, bool isFavorite, string mediaTitle)
{
    public long Id { get; } = id;
    public string WordOrExpression { get; } = wordOrExpression;
    public string NormalizedText { get; } = normalizedText;
    public string PersianMeaning { get; set; } = persianMeaning;
    public ImportantItemType Type { get; } = type;
    public string OriginalSubtitle { get; } = originalSubtitle;
    public string PersianSubtitle { get; } = persianSubtitle;
    public DateTimeOffset CreatedAt { get; } = createdAt;
    public long MediaId { get; } = mediaId;
    public int? Season { get; } = season;
    public int? Episode { get; } = episode;
    public TimeSpan PlaybackTimestamp { get; } = playbackTimestamp;
    public bool IsFavorite { get; } = isFavorite;
    public string MediaTitle { get; } = mediaTitle;
    public string Source => Type == ImportantItemType.Word && Season is null ? MediaTitle : Season is null ? MediaTitle : $"{MediaTitle} · S{Season:00}E{Episode:00}";
    public string TimestampText => PlaybackTimestamp.ToString(@"hh\:mm\:ss");
}

public sealed record LibraryGroup(
    long MediaId,
    string Title,
    MediaType Type,
    int? Season,
    int? Episode,
    int CardCount);
