using System.Diagnostics;
using System.Text.Json;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed class SetupDiagnosticsService(HttpClient httpClient, VlcClient vlcClient)
{
    public async Task<SetupStatus> CheckAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var vlcInstalled = FindExecutable("vlc.exe", [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VideoLAN", "VLC", "vlc.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "VideoLAN", "VLC", "vlc.exe")
        ]) is not null;
        var ollamaInstalled = FindOllamaExecutable() is not null;

        var vlc = await vlcClient.GetStatusAsync(settings.VlcHost, settings.VlcPort, settings.VlcPassword, cancellationToken)
            .ConfigureAwait(false);
        var (ollamaConnected, modelInstalled, ollamaMessage, modelMessage) =
            await CheckOllamaAsync(settings, cancellationToken).ConfigureAwait(false);

        return new SetupStatus(
            vlcInstalled,
            vlc.IsConnected,
            ollamaInstalled,
            ollamaConnected,
            modelInstalled,
            vlc.IsConnected ? "VLC is connected and ready." : vlc.Error ?? "VLC could not be reached.",
            ollamaMessage,
            modelMessage);
    }

    public static string? FindOllamaExecutable() => FindExecutable("ollama.exe", [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Ollama", "ollama.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Ollama", "ollama.exe")
    ]);

    public static async Task PullModelAsync(string model, IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var executable = FindOllamaExecutable() ?? throw new FileNotFoundException("Ollama is not installed.");
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("pull");
        startInfo.ArgumentList.Add(model);
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Ollama could not be started.");
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var line = await process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null) break;
            if (!string.IsNullOrWhiteSpace(line)) progress?.Report(line);
        }
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
            throw new InvalidOperationException((await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false)).Trim());
    }

    private async Task<(bool Connected, bool ModelInstalled, string Message, string ModelMessage)> CheckOllamaAsync(
        AppSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            if (!Uri.TryCreate(settings.OllamaEndpoint.TrimEnd('/') + "/api/tags", UriKind.Absolute, out var uri))
                return (false, false, "The Ollama address is invalid.", "Model was not checked.");
            using var response = await httpClient.GetAsync(uri, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return (false, false, $"Ollama returned HTTP {(int)response.StatusCode}.", "Model was not checked.");
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var installed = json.RootElement.TryGetProperty("models", out var models) && models.EnumerateArray().Any(item =>
                item.TryGetProperty("name", out var name) && ModelNamesMatch(name.GetString(), settings.OllamaModel));
            return (true, installed, "Ollama is running.", installed
                ? $"Model {settings.OllamaModel} is installed."
                : $"Model {settings.OllamaModel} must be downloaded.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return (false, false, "Ollama is installed but is not responding.", "Model was not checked.");
        }
    }

    private static bool ModelNamesMatch(string? installed, string requested)
    {
        if (string.IsNullOrWhiteSpace(installed)) return false;
        return string.Equals(installed, requested, StringComparison.OrdinalIgnoreCase)
            || string.Equals(installed, requested + ":latest", StringComparison.OrdinalIgnoreCase);
    }

    private static string? FindExecutable(string executable, IEnumerable<string> commonPaths)
    {
        var processPath = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executable))
            .Select(process => { try { return process.MainModule?.FileName; } catch { return null; } })
            .FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));
        if (processPath is not null) return processPath;
        var fromCommonPath = commonPaths.FirstOrDefault(File.Exists);
        if (fromCommonPath is not null) return fromCommonPath;
        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator)
            .Select(folder => Path.Combine(folder.Trim(), executable)).FirstOrDefault(File.Exists);
    }
}
