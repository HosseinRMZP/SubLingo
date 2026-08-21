using SubLingo.Services;

namespace SubLingo.Tests;

public sealed class SubtitleParserTests
{
    private readonly SubtitleParser _parser = new();

    [Fact]
    public void ParsesSingleAndMultiLineCuesWithMilliseconds()
    {
        const string srt = """
            1
            00:00:01,250 --> 00:00:03,900
            Hello there.

            2
            00:00:04.000 --> 00:00:06.075
            This is line one.
            And this is line two.
            """;
        var cues = _parser.Parse(srt);
        Assert.Equal(2, cues.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(1250), cues[0].Start);
        Assert.Equal(TimeSpan.FromMilliseconds(3900), cues[0].End);
        Assert.Equal("This is line one. And this is line two.", cues[1].Text);
    }

    [Fact]
    public void SupportsUtf8TextAndRemovesHtmlTags()
    {
        const string srt = "\uFEFF1\n00:00:01,000 --> 00:00:02,000\n<i>Café</i> &amp; naïve — سلام\n\n";
        var cue = Assert.Single(_parser.Parse(srt));
        Assert.Equal("Café & naïve — سلام", cue.Text);
    }

    [Fact]
    public void IgnoresMalformedAndEmptyBlocks()
    {
        const string srt = "bad block\n\n1\n00:00:01,000 --> 00:00:02,000\n\n\n2\n00:00:03,000 --> 00:00:04,000\nValid";
        var cue = Assert.Single(_parser.Parse(srt));
        Assert.Equal("Valid", cue.Text);
    }

    [Fact]
    public async Task SubtitleServiceUsesLoadedCuesForLookup()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var temp = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(temp, "1\n00:00:10,000 --> 00:00:12,000\nTarget\n\n2\n00:00:20,000 --> 00:00:22,000\nLater", cancellationToken);
            var service = new SubtitleService(_parser);
            await service.LoadAsync(temp, cancellationToken);
            Assert.Equal("Target", service.FindAt(TimeSpan.FromSeconds(11))?.Text);
            Assert.Null(service.FindAt(TimeSpan.FromSeconds(15)));
        }
        finally { File.Delete(temp); }
    }

    [Fact]
    public async Task ReturnsUpcomingCuesForBackgroundPrefetch()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var temp = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(temp,
                "1\n00:00:01,000 --> 00:00:02,000\nOne\n\n2\n00:00:03,000 --> 00:00:04,000\nTwo\n\n3\n00:00:05,000 --> 00:00:06,000\nThree", cancellationToken);
            var service = new SubtitleService(_parser);
            await service.LoadAsync(temp, cancellationToken);
            var upcoming = service.GetUpcoming(TimeSpan.FromSeconds(3.5), 2);
            Assert.Equal(["Two", "Three"], upcoming.Select(cue => cue.Text));
        }
        finally { File.Delete(temp); }
    }
}
