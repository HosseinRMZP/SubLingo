using System.Net.Http.Headers;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using SubLingo.Models;

namespace SubLingo.Services;

public sealed class VlcClient(HttpClient httpClient)
{
    public async Task<VlcStatus> GetStatusAsync(string host, int port, string password, CancellationToken cancellationToken = default)
    {
        try
        {
            var builder = new UriBuilder(Uri.UriSchemeHttp, host, port, "/requests/status.json");
            using var request = new HttpRequestMessage(HttpMethod.Get, builder.Uri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(":" + password)));
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new VlcStatus(false, PlaybackState.Disconnected, TimeSpan.Zero, null, null,
                    response.StatusCode == System.Net.HttpStatusCode.Unauthorized ? "VLC password is incorrect." : $"VLC returned HTTP {(int)response.StatusCode}.");
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var root = json.RootElement;
            var seconds = root.TryGetProperty("time", out var time) && time.TryGetDouble(out var parsedTime) ? parsedTime : 0;
            var stateText = root.TryGetProperty("state", out var state) ? state.GetString() : null;
            var playbackState = stateText switch { "playing" => PlaybackState.Playing, "paused" => PlaybackState.Paused, _ => PlaybackState.Stopped };
            var (path, name) = ExtractMedia(root);
            return new VlcStatus(true, playbackState, TimeSpan.FromSeconds(seconds), path, name);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or UriFormatException)
        {
            var running = false;
            try { running = Process.GetProcessesByName("vlc").Length > 0; } catch (InvalidOperationException) { }
            var error = running
                ? $"VLC is open, but its HTTP interface is disabled or unreachable on {host}:{port}."
                : "VLC is not running.";
            return new VlcStatus(false, PlaybackState.Disconnected, TimeSpan.Zero, null, null, error);
        }
    }

    private static (string? Path, string? Name) ExtractMedia(JsonElement root)
    {
        string? filename = null;
        if (root.TryGetProperty("information", out var information) && information.TryGetProperty("category", out var category)
            && category.TryGetProperty("meta", out var meta))
        {
            if (meta.TryGetProperty("filename", out var file)) filename = file.GetString();
            if (meta.TryGetProperty("url", out var url) && Uri.TryCreate(url.GetString(), UriKind.Absolute, out var uri) && uri.IsFile)
                return (uri.LocalPath, filename ?? Path.GetFileName(uri.LocalPath));
        }
        return (filename, filename);
    }
}
