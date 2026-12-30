using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Steam;

namespace JrpgWatchtower.UnitTests.Steam;

public class GameplayFactsTests
{
    [Theory]
    [InlineData("RPG,Turn-Based Combat", "", CombatStyle.TurnBased)]
    [InlineData("RPG", "A turn-based RPG adventure.", CombatStyle.TurnBased)]
    [InlineData("RPG,Turn-Based Combat,Tactical RPG", "", CombatStyle.TurnBased)]
    [InlineData("Turn-Based Tactics,Tactical RPG,Strategy RPG", "", CombatStyle.TacticalTurnBased)]
    [InlineData("RPG,Action RPG", "", CombatStyle.Action)]
    [InlineData("RPG,Action", "", CombatStyle.Action)]
    [InlineData("RPG,Action,Turn-Based Combat", "", CombatStyle.TurnBased)]
    [InlineData("RPG", "Blends turn-based and real-time combat.", CombatStyle.TurnBasedAndAction)]
    [InlineData("RPG,Life Sim", "A witch life-sim.", CombatStyle.NotStated)]
    public void Read_FindsTheCombatStyle(string tags, string summary, CombatStyle expected) =>
        Assert.Equal(expected, Read("", tags, summary).Combat);

    [Fact]
    public void Read_QuotesTheSentenceThatSaysMostAboutThePartySize()
    {
        var facts = Read(
            "[h2]■Story[/h2]\nEight heroes must unite.\n[h2]■Characters[/h2]\nChoose from eight protagonists, and recruit over twenty allies to your party\n[h2]■Graphics[/h2]");

        Assert.True(facts.HasParty);
        Assert.Equal("Choose from eight protagonists, and recruit over twenty allies to your party", facts.PartyQuote);
    }

    [Fact]
    public void Read_IgnoresBonusItemsThatMentionCharacters()
    {
        var facts = Read("[p]Outfit Swap Pack for the Eight Protagonists[/p][p]Eight button badges of the eight heroes[/p]");

        Assert.False(facts.HasParty);
        Assert.Null(facts.PartyQuote);
    }

    [Fact]
    public void Read_KeepsStoryTextOutOfTheQuote()
    {
        var facts = Read("Some dungeons present dangerous challenges for your party.");

        Assert.True(facts.HasParty);
        Assert.Null(facts.PartyQuote);
    }

    [Theory]
    [InlineData("[p]Rebuild the town of [b]Emberville[/b][/p]", "", true, "Rebuild the town of Emberville")]
    [InlineData("Features base building and fishing. Build your own base in the city.", "", true, "Build your own base in the city.")]
    [InlineData("", "Base Building", true, null)]
    [InlineData("The heroes stand up to restore the village.", "", false, null)]
    public void Read_FindsTownBuilding(string description, string tags, bool expected, string? quote)
    {
        var facts = Read(description, tags);

        Assert.Equal(expected, facts.HasTownBuilding);
        Assert.Equal(quote, facts.TownBuildingQuote);
    }

    [Fact]
    public void Read_LeavesWhatIsNotSaidUnstated() =>
        Assert.Equal(new GameplayFacts(CombatStyle.NotStated, false, null, false, null), Read("A story."));

    private static GameplayFacts Read(string description, string tags = "", string summary = "") =>
        GameplayFacts.Read(tags.Split(',').ToHashSet(), summary, description);
}
