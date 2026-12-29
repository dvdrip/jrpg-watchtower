using JrpgWatchtower.Infrastructure.Dashboard;

namespace JrpgWatchtower.UnitTests.Dashboard;

public class WatchlistMatcherTests
{
    private static readonly Dictionary<Guid, string> NoSources = [];

    [Theory]
    [InlineData("Final Fantasy", "Final Fantasy™ sale")]
    [InlineData("Final Fantasy", "FINAL FANTASY® XIV")]
    [InlineData("Final Fantasy™", "Final Fantasy sale")]
    [InlineData("Final Fantasy® XVI", "Final Fantasy XVI out")]
    [InlineData("Clair Obscur: Expedition 33", "Clair Obscur™: Expedition 33 patch")]
    [InlineData("Final Fantasy", "Final\u00a0Fantasy sale")]
    [InlineData("Final Fantasy", "New: (Final Fantasy)")]
    [InlineData("Baldur's Gate", "Baldur’s Gate patch")]
    [InlineData("Baldur’s Gate", "Baldurʼs Gate patch")]
    [InlineData("Spider-Man", "Spider–Man trailer")]
    [InlineData("Pokemon", "Pokémon Day")]
    [InlineData("Pokémon", "Pokemon Day")]
    [InlineData("100% [x]", "Is 100% [x] good?")]
    [InlineData("Ys", "Ys \ud83d")]
    [InlineData("ドラゴンクエスト", "新作ドラゴンクエストの発表")]
    [InlineData("ペルソナ", "ペルソナ5の発売日")]
    [InlineData("ドラゴンクエスト", "HDドラゴンクエストVII")]
    public void Matches(string name, string title) => Assert.True(IsMatch(name, title));

    [Theory]
    [InlineData("FF", "Special offer on staff picks")]
    [InlineData("FF", "FFž and FFя")]
    [InlineData("FF", "FF7 is out")]
    [InlineData("Final Fantasy", "Final Fantasyland")]
    [InlineData("100% [x]", "1000 x")]
    [InlineData("ドラ", "トラブル発生")]
    [InlineData("™", "Anything at all")]
    [InlineData(" ", "Anything at all")]
    public void DoesNotMatch(string name, string title) => Assert.False(IsMatch(name, title));

    [Fact]
    public void ExcludedTopicsOnlyApplyToTheirOwnEntry()
    {
        var matcher = new WatchlistMatcher(
            [new(["Final Fantasy"], ["mobile"]), new(["Chocobo"], [])],
            NoSources);

        Assert.False(matcher.IsMatch("Final Fantasy mobile™ game", []));
        Assert.True(matcher.IsMatch("Final Fantasy automobile", []));
        Assert.True(matcher.IsMatch("Final Fantasy mobile game with Chocobo", []));
    }

    [Fact]
    public void MatchesByTheNameOfTheSource()
    {
        var steam = Guid.NewGuid();
        var other = Guid.NewGuid();
        var matcher = new WatchlistMatcher(
            [new(["Slay the Spire"], ["merch"])],
            new Dictionary<Guid, string> { [steam] = "Slay the Spire™ (Steam)", [other] = "Gematsu" });

        Assert.Equal([steam], matcher.MatchingSourceIds);
        Assert.True(matcher.IsMatch("Patch notes", [other, steam]));
        Assert.False(matcher.IsMatch("Patch notes", [other]));
        Assert.False(matcher.IsMatch("New merch", [steam]));
    }

    private static bool IsMatch(string name, string title) =>
        new WatchlistMatcher([new([name], [])], NoSources).IsMatch(title, []);
}
