using System.Net;
using System.Text;
using SubLingo.Models;
using SubLingo.Services;

namespace SubLingo.Tests;

public sealed class SetupDiagnosticsServiceTests
{
    [Fact]
    public async Task ReportsConnectedServicesAndInstalledModel()
    {
        using var http = new HttpClient(new SetupHandler());
        var service = new SetupDiagnosticsService(http, new VlcClient(http));

        var status = await service.CheckAsync(new AppSettings
        {
            VlcPassword = "secret",
            OllamaModel = "translategemma:4b"
        }, TestContext.Current.CancellationToken);

        Assert.True(status.VlcConnected);
        Assert.True(status.OllamaConnected);
        Assert.True(status.ModelInstalled);
        Assert.True(status.Ready);
    }

    private sealed class SetupHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var json = request.RequestUri?.AbsolutePath == "/api/tags"
                ? "{\"models\":[{\"name\":\"translategemma:4b\"}]}"
                : "{\"time\":12,\"state\":\"playing\",\"information\":{\"category\":{\"meta\":{\"filename\":\"movie.mkv\"}}}}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}
