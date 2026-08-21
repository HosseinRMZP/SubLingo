using System.Net;
using System.Text;
using SubLingo.Models;
using SubLingo.Services;

namespace SubLingo.Tests;

public sealed class VlcClientTests
{
    [Fact]
    public async Task ReadsPlayingFileAndFeedsAutomaticMediaIdentification()
    {
        const string json = """
            {
              "time": 736.5,
              "state": "playing",
              "information": { "category": { "meta": {
                "filename": "Ted.Lasso.S02E05.1080p.WEB-DL.mkv",
                "url": "file:///C:/Videos/Ted.Lasso.S02E05.1080p.WEB-DL.mkv"
              } } }
            }
            """;
        using var http = new HttpClient(new JsonHandler(json));
        var status = await new VlcClient(http).GetStatusAsync("127.0.0.1", 8080, "secret", TestContext.Current.CancellationToken);
        var media = new MediaNameParser().Parse(status.MediaPath!);

        Assert.True(status.IsConnected);
        Assert.Equal(PlaybackState.Playing, status.State);
        Assert.Equal(TimeSpan.FromSeconds(736.5), status.Position);
        Assert.Equal("Ted Lasso", media.Title);
        Assert.Equal(2, media.Season);
        Assert.Equal(5, media.Episode);
    }

    private sealed class JsonHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
    }
}
