using SubLingo.Infrastructure;
using SubLingo.Models;
using SubLingo.Services;

namespace SubLingo.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _service;
    public SettingsViewModel(AppSettings settings, SettingsService service)
    {
        Settings = settings;
        _service = service;
        SaveCommand = new AsyncRelayCommand(SaveAndNotifyAsync);
    }
    public AppSettings Settings { get; }
    public IReadOnlyList<string> Levels { get; } = ["A2", "B1", "B2", "C1", "C2"];
    public IReadOnlyList<string> Providers { get; } = ["Smart Dictionary", "Ollama Local", "Free", "OpenAI", "Mock"];
    public IReadOnlyList<string> Positions { get; } =
        ["TopLeft", "TopCenter", "TopRight", "BottomLeft", "BottomCenter", "BottomRight"];
    public event EventHandler? Saved;
    public AsyncRelayCommand SaveCommand { get; }
    public async Task SaveAndNotifyAsync()
    {
        Settings.OverlayDurationSeconds = Math.Clamp(Settings.OverlayDurationSeconds, 2, 30);
        await _service.SaveAsync(Settings);
        Saved?.Invoke(this, EventArgs.Empty);
    }
}
