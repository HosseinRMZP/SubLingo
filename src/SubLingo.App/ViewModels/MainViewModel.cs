using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using Microsoft.Win32;
using SubLingo.Infrastructure;
using SubLingo.Models;
using SubLingo.Services;

namespace SubLingo.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly SubtitleService _subtitles;
    private readonly VlcClient _vlc;
    private readonly MediaNameParser _mediaParser;
    private readonly FlashcardService _flashcards;
    private readonly TranslationCacheService _cache;
    private readonly HttpClient _httpClient;
    private readonly AppLogger _logger;
    private readonly System.Windows.Threading.DispatcherTimer _pollTimer;
    private readonly System.Windows.Threading.DispatcherTimer _overlayTimer;
    private readonly CancellationTokenSource _prefetchCancellation = new();
    private CancellationTokenSource? _translateCancellation;
    private CancellationTokenSource? _overlayCancellation;
    private bool _polling;
    private bool _overlayUpdating;
    private bool _prefetchRunning;
    private bool _isOverlayEnabled;
    private TimeSpan? _lastOverlayCueStart;
    private string _vlcStatus = "VLC Disconnected";
    private string _vlcStatusColor = "#EF6A76";
    private string _statusMessage = "Ready";
    private string? _subtitlePath;
    private string _mediaTitle = "No media";
    private string _mediaType = "Unknown";
    private int? _season;
    private int? _episode;
    private int? _year;
    private VlcStatus _lastVlc = new(false, PlaybackState.Disconnected, TimeSpan.Zero, null, null);

    public MainViewModel(AppSettings settings, SettingsService settingsService, SubtitleService subtitles,
        VlcClient vlc, MediaNameParser mediaParser, FlashcardService flashcards, TranslationCacheService cache,
        HttpClient httpClient, AppLogger logger)
    {
        Settings = settings;
        _settingsService = settingsService;
        _subtitles = subtitles;
        _vlc = vlc;
        _mediaParser = mediaParser;
        _flashcards = flashcards;
        _cache = cache;
        _httpClient = httpClient;
        _logger = logger;
        SelectSubtitleCommand = new AsyncRelayCommand(SelectSubtitleAsync);
        TranslateCommand = new AsyncRelayCommand(ToggleOverlayAsync);
        SaveMediaCommand = new AsyncRelayCommand(SaveMediaAsync);
        _pollTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _pollTimer.Tick += async (_, _) => await RefreshVlcAsync();
        _pollTimer.Start();
        _overlayTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _overlayTimer.Tick += async (_, _) => await RefreshLiveOverlayAsync();
        _ = RefreshVlcAsync();
        _ = WarmUpOllamaAsync();
    }

    public AppSettings Settings { get; }
    public bool AllowExit { get; set; }
    public string VlcStatus { get => _vlcStatus; private set => Set(ref _vlcStatus, value); }
    public string VlcStatusColor { get => _vlcStatusColor; private set => Set(ref _vlcStatusColor, value); }
    public bool IsOverlayEnabled { get => _isOverlayEnabled; private set => Set(ref _isOverlayEnabled, value); }
    public string StatusMessage { get => _statusMessage; private set => Set(ref _statusMessage, value); }
    public string? SubtitlePath { get => _subtitlePath; private set => Set(ref _subtitlePath, value); }
    public string MediaTitle { get => _mediaTitle; set => Set(ref _mediaTitle, value); }
    public string MediaType { get => _mediaType; set => Set(ref _mediaType, value); }
    public int? Season { get => _season; set => Set(ref _season, value); }
    public int? Episode { get => _episode; set => Set(ref _episode, value); }
    public int? Year { get => _year; set => Set(ref _year, value); }
    public AsyncRelayCommand SelectSubtitleCommand { get; }
    public AsyncRelayCommand TranslateCommand { get; }
    public AsyncRelayCommand SaveMediaCommand { get; }
    public event EventHandler<OverlayRequestEventArgs>? OverlayRequested;
    public event EventHandler? OverlayCloseRequested;

    public async Task RefreshVlcAsync()
    {
        if (_polling) return;
        _polling = true;
        try
        {
            var status = await _vlc.GetStatusAsync(Settings.VlcHost, Settings.VlcPort, Settings.VlcPassword);
            VlcStatus = status.IsConnected ? $"VLC Connected · {status.State}" : status.Error ?? "VLC Disconnected";
            VlcStatusColor = status.IsConnected ? "#67D5B5" : status.Error?.StartsWith("VLC is open", StringComparison.Ordinal) == true ? "#F4B860" : "#EF6A76";
            if (!status.IsConnected) { _lastVlc = status; return; }
            if (!string.Equals(_lastVlc.MediaPath, status.MediaPath, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(status.MediaPath))
            {
                ApplyMedia(_mediaParser.Parse(status.MediaPath));
                if (Settings.AutoDetectSubtitles && File.Exists(status.MediaPath)) await TryAutoDetectSubtitleAsync(status.MediaPath);
            }
            _lastVlc = status;
            QueueTranslationPrefetch(status.Position);
        }
        catch (Exception ex) { await _logger.ErrorAsync("VLC refresh failed", ex); }
        finally { _polling = false; }
    }

    public async Task TranslateCurrentAsync()
    {
        try
        {
            _translateCancellation?.Cancel();
            _translateCancellation?.Dispose();
            _translateCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var token = _translateCancellation.Token;
            StatusMessage = "Reading VLC…";
            var vlc = await _vlc.GetStatusAsync(Settings.VlcHost, Settings.VlcPort, Settings.VlcPassword, token);
            _lastVlc = vlc;
            if (!vlc.IsConnected) { ShowError(vlc.Error ?? "VLC is not connected."); return; }
            if (SubtitlePath is null) { ShowError("Select an SRT subtitle first."); return; }
            var cue = _subtitles.FindAt(vlc.Position);
            if (cue is null) { ShowError("No subtitle is active at this moment."); return; }
            StatusMessage = "Translating…";
            var translation = await CreateTranslationService().AnalyzeAsync(cue.Text, Settings.EnglishLevel, token);
            var media = CurrentMedia(vlc.MediaPath);
            OverlayRequested?.Invoke(this, new OverlayRequestEventArgs(translation, media, vlc.Position, Settings.OverlayDurationSeconds, Settings.OverlayPosition));
            StatusMessage = "Translation shown";
        }
        catch (OperationCanceledException) { StatusMessage = "Translation timed out."; }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or InvalidOperationException)
        {
            await _logger.ErrorAsync("Translation failed", ex);
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            await _logger.ErrorAsync("Core translation flow failed", ex);
            ShowError("Could not translate the current subtitle.");
        }
    }

    public async Task ToggleOverlayAsync()
    {
        if (IsOverlayEnabled)
        {
            StopLiveOverlay();
            StatusMessage = "Live overlay off";
            return;
        }

        if (SubtitlePath is null)
        {
            ShowError("Select an SRT subtitle first.");
            return;
        }

        IsOverlayEnabled = true;
        _lastOverlayCueStart = null;
        _overlayCancellation = new CancellationTokenSource();
        _overlayTimer.Start();
        StatusMessage = "Live overlay on · Press F1 to hide";
        await RefreshLiveOverlayAsync();
    }

    private async Task RefreshLiveOverlayAsync()
    {
        if (!IsOverlayEnabled || _overlayUpdating) return;
        _overlayUpdating = true;
        try
        {
            var token = _overlayCancellation?.Token ?? CancellationToken.None;
            var vlc = await _vlc.GetStatusAsync(Settings.VlcHost, Settings.VlcPort, Settings.VlcPassword, token);
            _lastVlc = vlc;
            if (!vlc.IsConnected)
            {
                VlcStatus = vlc.Error ?? "VLC Disconnected";
                return;
            }

            var cue = _subtitles.FindAt(vlc.Position);
            if (cue is null || cue.Start == _lastOverlayCueStart) return;
            _lastOverlayCueStart = cue.Start;
            var translation = await CreateTranslationService().AnalyzeAsync(cue.Text, Settings.EnglishLevel, token);
            if (!IsOverlayEnabled || token.IsCancellationRequested) return;
            OverlayRequested?.Invoke(this, new OverlayRequestEventArgs(
                translation, CurrentMedia(vlc.MediaPath), vlc.Position,
                Settings.OverlayDurationSeconds, Settings.OverlayPosition, true));
            StatusMessage = "Live overlay on · Press F1 to hide";
            QueueTranslationPrefetch(vlc.Position);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or InvalidOperationException)
        {
            await _logger.ErrorAsync("Live overlay translation failed", ex);
            StatusMessage = ex.Message;
        }
        catch (Exception ex)
        {
            await _logger.ErrorAsync("Live overlay update failed", ex);
            StatusMessage = "Could not update the live overlay.";
        }
        finally { _overlayUpdating = false; }
    }

    private void StopLiveOverlay()
    {
        IsOverlayEnabled = false;
        _overlayTimer.Stop();
        _overlayCancellation?.Cancel();
        _overlayCancellation?.Dispose();
        _overlayCancellation = null;
        _lastOverlayCueStart = null;
        OverlayCloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void QueueTranslationPrefetch(TimeSpan position)
    {
        if (_prefetchRunning || SubtitlePath is null || !SupportsPrefetch()) return;
        _prefetchRunning = true;
        _ = PrefetchUpcomingAsync(position);
    }

    private async Task PrefetchUpcomingAsync(TimeSpan position)
    {
        try
        {
            var token = _prefetchCancellation.Token;
            var service = CreateTranslationService();
            var count = Settings.TranslationProvider.StartsWith("Ollama", StringComparison.OrdinalIgnoreCase) ? 8 : 3;
            foreach (var cue in _subtitles.GetUpcoming(position, count))
            {
                token.ThrowIfCancellationRequested();
                await service.AnalyzeAsync(cue.Text, Settings.EnglishLevel, token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or InvalidOperationException)
        {
            await _logger.ErrorAsync("Subtitle translation prefetch failed", ex);
        }
        finally { _prefetchRunning = false; }
    }

    private bool SupportsPrefetch() => Settings.TranslationProvider is "Smart Dictionary" or "Free" or "Ollama Local" or "Ollama";

    public Task<long> StarAsync(ImportantItem item, TranslationResult result, MediaInfo media, TimeSpan timestamp) =>
        _flashcards.StarAsync(item, result, media, timestamp);

    private async Task SaveMediaAsync()
    {
        if (string.IsNullOrWhiteSpace(MediaTitle)) { ShowError("Enter a media title first."); return; }
        await _flashcards.SaveMediaAsync(CurrentMedia(_lastVlc.MediaPath));
        StatusMessage = "Media details saved";
    }

    public async Task SettingsChangedAsync()
    {
        await _settingsService.SaveAsync(Settings);
        StatusMessage = "Settings saved";
    }

    public async Task WarmUpOllamaAsync()
    {
        if (!Settings.TranslationProvider.StartsWith("Ollama", StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            StatusMessage = "Loading local translation model…";
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            var provider = new OllamaTranslationService(
                _httpClient, Settings.OllamaEndpoint, Settings.OllamaModel, new VocabularyExtractor());
            await provider.WarmUpAsync(timeout.Token);
            StatusMessage = "Local translation model ready";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            await _logger.ErrorAsync("Ollama warm-up failed", ex);
            StatusMessage = ex.Message;
        }
    }

    private ITranslationService CreateTranslationService()
    {
        ITranslationService provider = Settings.TranslationProvider.ToUpperInvariant() switch
        {
            "OPENAI" => new OpenAITranslationService(_httpClient, Settings.ApiKey, Settings.OpenAiModel),
            "OLLAMA LOCAL" or "OLLAMA" => new OllamaTranslationService(
                _httpClient, Settings.OllamaEndpoint, Settings.OllamaModel, new VocabularyExtractor()),
            "SMART DICTIONARY" => new SmartDictionaryTranslationService(
                new MyMemoryTranslationService(_httpClient, new VocabularyExtractor()),
                new VocabularyExtractor(), new SmartDictionary()),
            "MOCK" => new MockTranslationService(),
            _ => new MyMemoryTranslationService(_httpClient, new VocabularyExtractor())
        };
        return new CachedTranslationService(provider, _cache);
    }

    private async Task SelectSubtitleAsync()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "SubRip subtitle (*.srt)|*.srt", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog() != true) return;
        await LoadSubtitleAsync(dialog.FileName);
    }

    private async Task TryAutoDetectSubtitleAsync(string mediaPath)
    {
        var candidates = _subtitles.FindCandidates(mediaPath);
        if (candidates.Count == 1) await LoadSubtitleAsync(candidates[0]);
        else if (candidates.Count > 1) StatusMessage = $"Found {candidates.Count} subtitle candidates; choose one.";
    }

    private async Task LoadSubtitleAsync(string path)
    {
        try
        {
            await _subtitles.LoadAsync(path);
            SubtitlePath = path;
            StatusMessage = $"Loaded {Path.GetFileName(path)}";
            QueueTranslationPrefetch(_lastVlc.Position);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await _logger.ErrorAsync("Subtitle load failed", ex);
            ShowError("The subtitle file could not be read.");
        }
    }

    private void ApplyMedia(MediaInfo media)
    {
        MediaTitle = media.Title; MediaType = media.Type.ToString(); Season = media.Season; Episode = media.Episode; Year = media.Year;
    }

    private MediaInfo CurrentMedia(string? path) => new(MediaTitle,
        Enum.TryParse<SubLingo.Models.MediaType>(MediaType, out var type) ? type : SubLingo.Models.MediaType.Unknown,
        Season, Episode, Year, path);

    private void ShowError(string message) { StatusMessage = message; }

    public void Dispose()
    {
        _pollTimer.Stop();
        StopLiveOverlay();
        _prefetchCancellation.Cancel();
        _prefetchCancellation.Dispose();
        _translateCancellation?.Cancel();
        _translateCancellation?.Dispose();
    }
}

public sealed record OverlayRequestEventArgs(
    TranslationResult Translation,
    MediaInfo Media,
    TimeSpan Timestamp,
    int DurationSeconds,
    string Position,
    bool Persistent = false);
