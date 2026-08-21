namespace SubLingo.Models;

public sealed class AppSettings
{
    public bool SetupCompleted { get; set; }
    public bool SmartDictionaryMigrationApplied { get; set; }
    public string VlcHost { get; set; } = "127.0.0.1";
    public int VlcPort { get; set; } = 8080;
    public string VlcPassword { get; set; } = string.Empty;
    public string TranslationProvider { get; set; } = "Smart Dictionary";
    public string ApiKey { get; set; } = string.Empty;
    public string OpenAiModel { get; set; } = "gpt-5-mini";
    public string OllamaEndpoint { get; set; } = "http://127.0.0.1:11434";
    public string OllamaModel { get; set; } = "translategemma:4b";
    public string EnglishLevel { get; set; } = "B2";
    public int OverlayDurationSeconds { get; set; } = 5;
    public string OverlayPosition { get; set; } = "BottomCenter";
    public string Hotkey { get; set; } = "F1";
    public bool AutoDetectSubtitles { get; set; } = true;
    public bool StartMinimized { get; set; }
    public bool CloseToTray { get; set; } = true;
}
