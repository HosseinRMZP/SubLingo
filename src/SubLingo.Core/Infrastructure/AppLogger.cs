using System.Text.Json;

namespace SubLingo.Infrastructure;

public sealed class AppLogger(AppPaths paths)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string LogPath => Path.Combine(paths.LogsDirectory, $"sublingo-{DateTime.UtcNow:yyyyMMdd}.log");

    public Task InfoAsync(string message) => WriteAsync("Information", message, null);
    public Task ErrorAsync(string message, Exception? exception = null) => WriteAsync("Error", message, exception);

    private async Task WriteAsync(string level, string message, Exception? exception)
    {
        var entry = JsonSerializer.Serialize(new
        {
            timestamp = DateTimeOffset.UtcNow,
            level,
            message,
            exception = exception?.GetType().Name
        });
        await _gate.WaitAsync();
        try { await File.AppendAllTextAsync(LogPath, entry + Environment.NewLine); }
        finally { _gate.Release(); }
    }
}
