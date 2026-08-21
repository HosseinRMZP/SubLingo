using System.Net.Http;
using System.Windows;
using SubLingo.Data;
using SubLingo.Infrastructure;
using SubLingo.Services;
using SubLingo.ViewModels;
using SubLingo.Views;

namespace SubLingo;

public partial class App : System.Windows.Application
{
    private NotifyIcon? _tray;
    private AppLogger? _logger;
    private SingleInstanceService? _singleInstance;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _singleInstance = new SingleInstanceService();
        if (!_singleInstance.IsOwner)
        {
            _singleInstance.NotifyExistingInstance();
            Shutdown();
            return;
        }
        DispatcherUnhandledException += (_, args) =>
        {
            _ = _logger?.ErrorAsync("Unhandled UI error", args.Exception);
            System.Windows.MessageBox.Show("An unexpected error occurred. Details were written to the log.", "SubLingo");
            args.Handled = true;
        };

        var paths = new AppPaths();
        _logger = new AppLogger(paths);
        var database = new AppDatabase(paths);
        try { await database.InitializeAsync(); }
        catch (Exception ex)
        {
            await _logger.ErrorAsync("Database initialization failed", ex);
            System.Windows.MessageBox.Show("SubLingo could not initialize its database.", "SubLingo");
            Shutdown(1);
            return;
        }

        var settingsService = new SettingsService(database);
        var settings = await settingsService.LoadAsync();
        if (!settings.SmartDictionaryMigrationApplied)
        {
            settings.SmartDictionaryMigrationApplied = true;
            if (settings.TranslationProvider is "Mock" or "Ollama Local" or "Ollama")
                settings.TranslationProvider = "Smart Dictionary";
            await settingsService.SaveAsync(settings);
        }
        var subtitleService = new SubtitleService(new SubtitleParser());
        var flashcards = new FlashcardService(database);
        var cache = new TranslationCacheService(database);
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        var vlcClient = new VlcClient(client);
        if (!settings.SetupCompleted)
        {
            var setup = new SetupWindow(settings, settingsService, new SetupDiagnosticsService(client, vlcClient));
            setup.ShowDialog();
        }
        var vm = new MainViewModel(settings, settingsService, subtitleService, vlcClient,
            new MediaNameParser(), flashcards, cache, client, _logger);
        var main = new MainWindow(vm, settingsService, flashcards, cache, client, _logger);
        MainWindow = main;
        _singleInstance.Listen(main);
        ConfigureTray(main, vm, flashcards);
        if (!settings.StartMinimized) main.Show();
        else _tray!.Visible = true;
    }

    private void ConfigureTray(MainWindow main, MainViewModel vm, FlashcardService flashcards)
    {
        _tray = new NotifyIcon { Text = "SubLingo", Icon = System.Drawing.SystemIcons.Information, Visible = true };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open SubLingo", null, (_, _) => ShowMain(main));
        menu.Items.Add("Library", null, (_, _) => new LibraryWindow(new LibraryViewModel(flashcards)).Show());
        menu.Items.Add("Settings", null, (_, _) => main.OpenSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => { vm.AllowExit = true; Shutdown(); });
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowMain(main);
    }

    private static void ShowMain(Window main) { main.Show(); main.WindowState = WindowState.Normal; main.Activate(); }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
