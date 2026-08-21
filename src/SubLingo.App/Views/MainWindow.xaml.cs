using System.ComponentModel;
using System.Net.Http;
using System.Windows;
using System.Windows.Interop;
using SubLingo.Infrastructure;
using SubLingo.Services;
using SubLingo.ViewModels;

namespace SubLingo.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly SettingsService _settingsService;
    private readonly FlashcardService _flashcards;
    private readonly TranslationCacheService _cache;
    private readonly HttpClient _httpClient;
    private readonly AppLogger _logger;
    private readonly HotkeyService _hotkey = new();
    private OverlayWindow? _overlay;

    public MainWindow(MainViewModel viewModel, SettingsService settingsService, FlashcardService flashcards,
        TranslationCacheService cache, HttpClient httpClient, AppLogger logger)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        _settingsService = settingsService; _flashcards = flashcards; _cache = cache; _httpClient = httpClient; _logger = logger;
        SourceInitialized += OnSourceInitialized;
        _viewModel.OverlayRequested += ShowOverlay;
        _viewModel.OverlayCloseRequested += (_, _) => CloseOverlay();
        _hotkey.Pressed += async (_, _) => await _viewModel.ToggleOverlayAsync();
    }

    private void OnSourceInitialized(object? sender, EventArgs e) => RegisterHotkey();

    private void RegisterHotkey()
    {
        try { _hotkey.Register(new WindowInteropHelper(this).Handle, _viewModel.Settings.Hotkey); }
        catch (Exception ex) when (ex is Win32Exception or ArgumentException)
        {
            System.Windows.MessageBox.Show(ex.Message, "Global hotkey", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ShowOverlay(object? sender, OverlayRequestEventArgs request)
    {
        var vm = new OverlayViewModel(request, item => _viewModel.StarAsync(item, request.Translation, request.Media, request.Timestamp));
        if (_overlay is { IsVisible: true })
        {
            _overlay.UpdateContent(vm, request.Position);
            return;
        }
        _overlay = new OverlayWindow(vm, request.DurationSeconds, request.Position, request.Persistent);
        _overlay.Closed += (_, _) => _overlay = null;
        _overlay.ShowNearVlc();
    }

    private void CloseOverlay()
    {
        _overlay?.Close();
        _overlay = null;
    }

    private void Library_Click(object sender, RoutedEventArgs e) => new LibraryWindow(new LibraryViewModel(_flashcards)) { Owner = this }.Show();
    private void Settings_Click(object sender, RoutedEventArgs e) => OpenSettings();

    public void OpenSettings()
    {
        var window = new SettingsWindow(new SettingsViewModel(_viewModel.Settings, _settingsService)) { Owner = IsVisible ? this : null };
        if (window.ShowDialog() == true)
        {
            RegisterHotkey();
            _ = _viewModel.WarmUpOllamaAsync();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_viewModel.Settings.CloseToTray && !_viewModel.AllowExit) { e.Cancel = true; Hide(); return; }
        _hotkey.Dispose(); _viewModel.Dispose(); base.OnClosing(e);
    }
}
