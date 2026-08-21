using System.Windows;
using System.Windows.Media;
using SubLingo.Models;
using SubLingo.Services;

namespace SubLingo.Views;

public partial class SetupWindow : Window
{
    private readonly AppSettings _settings;
    private readonly SettingsService _settingsService;
    private readonly SetupDiagnosticsService _diagnostics;

    public SetupWindow(AppSettings settings, SettingsService settingsService, SetupDiagnosticsService diagnostics)
    {
        InitializeComponent();
        DataContext = _settings = settings;
        _settingsService = settingsService;
        _diagnostics = diagnostics;
        VlcPassword.Password = settings.VlcPassword;
        Loaded += async (_, _) => await CheckAsync();
    }

    private void VlcPassword_Changed(object sender, RoutedEventArgs e) => _settings.VlcPassword = VlcPassword.Password;
    private async void CheckAgain_Click(object sender, RoutedEventArgs e) => await CheckAsync();

    private async Task CheckAsync()
    {
        SetBusy(true, "Checking local services...");
        try
        {
            var status = await _diagnostics.CheckAsync(_settings);
            SetResult(VlcIcon, VlcStatus, status.VlcConnected, status.VlcMessage);
            SetResult(OllamaIcon, OllamaStatus, status.OllamaConnected, status.OllamaMessage);
            SetResult(ModelIcon, ModelStatus, status.ModelInstalled, status.ModelMessage);
            OverallStatus.Text = status.Ready
                ? "Everything is ready. You can start using SubLingo."
                : "Complete the items marked in orange, then check again. You may continue and finish setup later in Settings.";
        }
        catch (Exception ex)
        {
            OverallStatus.Text = $"Setup check failed: {ex.Message}";
        }
        finally { SetBusy(false); }
    }

    private async void DownloadModel_Click(object sender, RoutedEventArgs e)
    {
        SetBusy(true, $"Downloading {_settings.OllamaModel}. This can take several minutes...");
        try
        {
            var progress = new Progress<string>(line => OverallStatus.Text = line);
            await SetupDiagnosticsService.PullModelAsync(_settings.OllamaModel, progress);
            await CheckAsync();
        }
        catch (Exception ex) { OverallStatus.Text = $"Model download failed: {ex.Message}"; }
        finally { SetBusy(false); }
    }

    private async void Continue_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _settings.SetupCompleted = true;
            if (_settings.TranslationProvider == "Mock") _settings.TranslationProvider = "Smart Dictionary";
            await _settingsService.SaveAsync(_settings);
            DialogResult = true;
        }
        catch (Exception ex) { OverallStatus.Text = $"Settings could not be saved: {ex.Message}"; }
    }

    private void SetBusy(bool busy, string? message = null)
    {
        BusyProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (message is not null) OverallStatus.Text = message;
    }

    private static void SetResult(System.Windows.Controls.TextBlock icon, System.Windows.Controls.TextBlock label,
        bool success, string message)
    {
        icon.Text = success ? "●" : "●";
        icon.Foreground = new SolidColorBrush(success
            ? System.Windows.Media.Color.FromRgb(0x67, 0xD5, 0xB5)
            : System.Windows.Media.Color.FromRgb(0xF1, 0xAE, 0x57));
        label.Text = message;
    }
}
