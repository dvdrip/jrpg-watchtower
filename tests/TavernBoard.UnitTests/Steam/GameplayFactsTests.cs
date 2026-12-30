using TavernBoard.Core.Enums;
using TavernBoard.Infrastructure.Steam;

namespace TavernBoard.UnitTests.Steam;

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
    [InlineData("RPG,Action", "This is not a turn-based game.", CombatStyle.Action)]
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
    [InlineData("Manage to escape the castle before dawn.", "", false, null)]
    [InlineData("Develop your character and save the kingdom.", "", false, null)]
    [InlineData("Upgrade your weapons in every town.", "", false, null)]
    [InlineData("Upgrade your base stats.", "", false, null)]
    [InlineData("Upgrade your base attack and defense.", "", false, null)]
    [InlineData("Manage the city guard.", "", false, null)]
    [InlineData("Forget complex base building.", "", false, null)]
    [InlineData("Build a base of operations.", "", true, "Build a base of operations.")]
    [InlineData("Upgrade your weapons in the city.", "", false, null)]
    [InlineData("The heroes stand up to restore the village.", "", false, null)]
    public void Read_FindsTownBuilding(string description, string tags, bool expected, string? quote)
    {
        var facts = Read(description, tags);

        Assert.Equal(expected, facts.HasTownBuilding);
        Assert.Equal(quote, facts.TownBuildingQuote);
    }

    [Theory]
    [InlineData("No party members, no help: you are alone.")]
    [InlineData("You don't recruit companions here.")]
    [InlineData("There aren’t any party members.")]
    [InlineData("You cannot recruit allies.")]
    [InlineData("A solo adventure with no recruitable characters.")]
    [InlineData("You are a fresh recruit in the royal army.")]
    [InlineData("We are still recruiting actors for the competition.")]
    public void Read_DoesNotClaimAParty(string description)
    {
        var facts = Read(description);

        Assert.False(facts.HasParty);
        Assert.Null(facts.PartyQuote);
    }

    [Theory]
    [InlineData("This isn't a turn-based RPG.", CombatStyle.Action)]
    [InlineData("Blends turn-based and real-time combat.", CombatStyle.TurnBasedAndAction)]
    [InlineData("A bullet hell, turn-based RPG.", CombatStyle.TurnBased)]
    [InlineData("Unlike a turn-based game, you never wait.", CombatStyle.Action)]
    public void Read_ChecksTheDescriptionBeforeTrustingALooseActionTag(string description, CombatStyle expected) =>
        Assert.Equal(expected, Read(description, "RPG,Action").Combat);

    [Theory]
    [InlineData("130 recruitable generals across ranks and elements")]
    [InlineData("Recruit 108 generals.")]
    [InlineData("Recruit over twenty warriors.")]
    public void Read_QuotesARecruitCountWhateverTheyAreCalled(string description)
    {
        var facts = Read(description);

        Assert.True(facts.HasParty);
        Assert.Equal(description, facts.PartyQuote);
    }

    [Theory]
    [InlineData("With 4 active and a total of 7 party members, that can be swapped anytime", "4 active, 7 total")]
    [InlineData("Customize a full party of up to six heroes", "Up to 6 members")]
    [InlineData("Join a party of eight, each with their own ambitions", "8 members")]
    [InlineData("Battles that feature six party members divided in two teams", "6 members")]
    [InlineData("Build a four-person party.", "4 members")]
    [InlineData("A party of two to four heroes", "2 to 4 members")]
    [InlineData("Manage and control a party of 5-6 heroes", "5 to 6 members")]
    [InlineData("A party of 4 - 6 heroes", "4 to 6 members")]
    [InlineData("A party of up to 2-4 heroes", "2 to 4 members")]
    [InlineData("Play 2 to 4 player co-op with heroes", null)]
    [InlineData("Control 3+ player characters with distinct strengths", "3+ characters")]
    [InlineData("A 1 to 4 character party", "1 to 4 members")]
    [InlineData("Dungeons are built for parties of two to five", "2 to 5 members")]
    [InlineData("Lead two to four heroes", "2 to 4 heroes")]
    [InlineData("Travel with two or three companions.", "You + 2 to 3")]
    [InlineData("Ten party members (max party size is 4)", "4 members")]
    [InlineData("Up to three party members can be placed on each row", "Up to 3 members")]
    [InlineData("Recruit allies and fight with four party members", "4 members")]
    [InlineData("Recruit up to 30 party members in towns and camps", null)]
    [InlineData("Recruit 3 additional party members of any class", null)]
    [InlineData("With over 40 party members to meet", null)]
    [InlineData("7 total party members to recruit and develop", null)]
    [InlineData("Travel with up to three companions.", "You + up to 3")]
    [InlineData("Explore a living world with three AI companions, known as Pawns.", "You + 3")]
    [InlineData("Choose your favorite protagonist and two companions from six different characters.", "You + 2")]
    [InlineData("Follow eight highly customisable characters on a journey", "8 characters")]
    [InlineData("You take control of four heroes, each with unique skills", "4 heroes")]
    [InlineData("Choose from eight protagonists, and recruit over twenty allies to your party", null)]
    [InlineData("Command a team of four unlikely heroes", "4 heroes")]
    [InlineData("Play as one of four heroes.", null)]
    [InlineData("Play as eight different characters", null)]
    [InlineData("New 108 Stars, A New Tale of Runes", null)]
    [InlineData("Each of the 19 Heroes possesses distinct abilities.", null)]
    [InlineData("Earn 3 stars on every stage", null)]
    [InlineData("Defeat the four evil heroes.", null)]
    [InlineData("9 romanceable characters", null)]
    [InlineData("Lead 1,200 characters", "1,200 characters")]
    [InlineData("With over 200+ companions to record", null)]
    [InlineData("Each hero has 3 active skills, 4 heroes in total", null)]
    [InlineData("Dozens of original characters and story arcs", null)]
    [InlineData("Over 300 years later, the heroes return.", null)]
    [InlineData("Dangerous challenges await your party.", null)]
    public void Read_FindsThePartySize(string description, string? expected) =>
        Assert.Equal(expected, Read(description).PartySize);

    [Theory]
    [InlineData("Explore a living world with three AI companions, known as Pawns.", true)]
    [InlineData("Build a four-person party.", true)]
    [InlineData("Each of the 19 Heroes possesses distinct abilities.", false)]
    public void Read_CountsASizedPartyAsAParty(string description, bool expected) =>
        Assert.Equal(expected, Read(description).HasParty);

    [Fact]
    public void Read_PrefersTheSurestPartySizeInAnySentence() =>
        Assert.Equal("4 members", Read("Meet eight unique heroes. Fight with a party of four.").PartySize);

    [Theory]
    [InlineData("Choose from eight protagonists, and recruit over twenty allies to your party", true, "20+")]
    [InlineData("Recruit up to 30 fighters.", true, "Up to 30")]
    [InlineData("Recruit up to 30 party members in towns and camps", true, "Up to 30")]
    [InlineData("130 recruitable generals across ranks", true, "130")]
    [InlineData("50+ recruitable characters", true, "50+")]
    [InlineData("Recruit over 1,000 unique monsters", true, "1,000+")]
    [InlineData("Recruit two-headed dragons", false, null)]
    [InlineData("Recruit your heroes", true, null)]
    [InlineData("Unique characters recruited from different eras.", true, null)]
    [InlineData("You don't recruit companions here.", false, null)]
    [InlineData("Join a party of eight", false, null)]
    [InlineData("You are a fresh recruit in the royal army.", false, null)]
    public void Read_FindsRecruiting(string description, bool expected, string? count)
    {
        var facts = Read(description);

        Assert.Equal(expected, facts.HasRecruiting);
        Assert.Equal(count, facts.RecruitCount);
    }

    [Fact]
    public void Read_RemovesListMarkup() =>
        Assert.Equal("Recruit four heroes", Read("[list][*]Recruit four heroes[/*][*]Explore[/*][/list]").PartyQuote);

    [Fact]
    public void Read_LeavesWhatIsNotSaidUnstated() =>
        Assert.Equal(new GameplayFacts(CombatStyle.NotStated, false, null, null, false, null, false, null), Read("A story."));

    private static GameplayFacts Read(string description, string tags = "", string summary = "") =>
        GameplayFacts.Read(tags.Split(',').ToHashSet(), summary, description);
}
