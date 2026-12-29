using JrpgWatchtower.Infrastructure.Publishing;

namespace JrpgWatchtower.UnitTests.Publishing;

public class SubstackPostUrlTests
{
    [Theory]
    [InlineData("https://jrpg.substack.com/p/new-game-announced", "https://jrpg.substack.com/p/new-game-announced")]
    [InlineData("https://news.example.com/p/new-game/", "https://news.example.com/p/new-game")]
    [InlineData("https://jrpg.substack.com/p/new-game?r=1a2b&utm_source=share#top", "https://jrpg.substack.com/p/new-game")]
    public void TryGetPublicPost_AcceptsPublicPosts(string url, string expected)
    {
        Assert.True(SubstackPostUrl.TryGetPublicPost(url, out var postUrl));
        Assert.Equal(expected, postUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/p/new-game")]
    [InlineData("about:blank")]
    [InlineData("ftp://jrpg.substack.com/p/new-game")]
    [InlineData("https://jrpg.substack.com/")]
    [InlineData("https://jrpg.substack.com/p/")]
    [InlineData("https://jrpg.substack.com/publish/post")]
    [InlineData("https://jrpg.substack.com/publish/post/123456")]
    [InlineData("https://jrpg.substack.com/publish/posts/detail/123456/share-center")]
    [InlineData("https://jrpg.substack.com/publish/p/new-game")]
    [InlineData("https://jrpg.substack.com/p/new-game/comments")]
    [InlineData("https://jrpg.substack.com/sign-in?next=/p/new-game")]
    [InlineData("https://jrpg.substack.com/p/0f8fad5b-d9cb-469f-a165-70867728950e")]
    public void TryGetPublicPost_RejectsEverythingElse(string? url)
    {
        Assert.False(SubstackPostUrl.TryGetPublicPost(url, out _));
    }
}
