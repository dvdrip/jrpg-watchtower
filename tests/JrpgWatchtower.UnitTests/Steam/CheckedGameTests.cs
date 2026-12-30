using JrpgWatchtower.Infrastructure.Steam;

namespace JrpgWatchtower.UnitTests.Steam;

public class CheckedGameTests
{
    [Fact]
    public void List_HasUsableEntries() =>
        Assert.All(CheckedGame.BySteamAppId.Values, game =>
        {
            Assert.StartsWith("https://", game.Source);
            Assert.Matches(@"^(Solo|You \+ \d|(Up to )?\d+ (active|members))$", game.PartySize ?? CheckedGame.Solo);
            Assert.True(game.RecruitCount is null || game.HasRecruiting == true);
            Assert.True(!game.IsRecruitCountSpoiler || game.RecruitCount is not null);
        });
}
