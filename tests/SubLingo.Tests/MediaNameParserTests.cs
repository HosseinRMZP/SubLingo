using SubLingo.Models;
using SubLingo.Services;

namespace SubLingo.Tests;

public sealed class MediaNameParserTests
{
    private readonly MediaNameParser _parser = new();

    [Theory]
    [InlineData("Ted.Lasso.S02E05.1080p.WEB-DL.mkv", "Ted Lasso", 2, 5)]
    [InlineData("Breaking.Bad.S05E14.720p.BluRay.mkv", "Breaking Bad", 5, 14)]
    [InlineData("Friends.3x07.1080p.mkv", "Friends", 3, 7)]
    [InlineData("show.s03e10.web-dl.mkv", "show", 3, 10)]
    public void ParsesTvEpisodes(string file, string title, int season, int episode)
    {
        var result = _parser.Parse(file);
        Assert.Equal(MediaType.TvShow, result.Type);
        Assert.Equal(title, result.Title);
        Assert.Equal(season, result.Season);
        Assert.Equal(episode, result.Episode);
    }

    [Theory]
    [InlineData("The.Social.Network.2010.1080p.BluRay.x264.mkv", "The Social Network", 2010)]
    [InlineData("Interstellar.2014.2160p.UHD.BluRay.mkv", "Interstellar", 2014)]
    public void ParsesMovies(string file, string title, int year)
    {
        var result = _parser.Parse(file);
        Assert.Equal(MediaType.Movie, result.Type);
        Assert.Equal(title, result.Title);
        Assert.Equal(year, result.Year);
    }
}
