using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.UnitTests.Ai;

public class VerificationPolicyTests
{
    [Fact]
    public void Evaluate_OfficialPrimarySourceVerifiesClaim()
    {
        var url = "https://publisher.example/announcement";
        var research = Research(
            [url],
            sources: [new(url, "Official announcement", null)]);
        var trustedSources = new[]
        {
            new TrustedSourceDto(url, ReliabilityLevel.Official, true, false)
        };

        var decision = VerificationPolicy.Evaluate(research, trustedSources);

        Assert.Equal(VerificationStatus.Verified, decision.Status);
    }

    [Fact]
    public void Evaluate_TwoIndependentReputableConfirmationsVerifyClaim()
    {
        const string original = "https://report.example/story";
        const string confirmationOne = "https://news-one.example/story";
        const string confirmationTwo = "https://news-two.example/story";
        var research = Research(
            [confirmationOne, confirmationTwo],
            sources:
            [
                new(original, "Original report", null),
                new(confirmationOne, "Confirmation one", null),
                new(confirmationTwo, "Confirmation two", null)
            ]);
        var trustedSources = new[]
        {
            new TrustedSourceDto(original, ReliabilityLevel.High, true, false),
            new TrustedSourceDto(confirmationOne, ReliabilityLevel.High, false, true),
            new TrustedSourceDto(confirmationTwo, ReliabilityLevel.High, false, true)
        };

        var decision = VerificationPolicy.Evaluate(research, trustedSources);

        Assert.Equal(VerificationStatus.Verified, decision.Status);
    }

    [Fact]
    public void Evaluate_OneIndependentConfirmationRejectsClaim()
    {
        const string original = "https://report.example/story";
        const string confirmation = "https://news-one.example/story";
        var research = Research(
            [confirmation],
            sources:
            [
                new(original, "Original report", null),
                new(confirmation, "Confirmation", null)
            ]);
        var trustedSources = new[]
        {
            new TrustedSourceDto(original, ReliabilityLevel.High, true, false),
            new TrustedSourceDto(confirmation, ReliabilityLevel.High, false, true)
        };

        var decision = VerificationPolicy.Evaluate(research, trustedSources);

        Assert.Equal(VerificationStatus.Rejected, decision.Status);
    }

    [Theory]
    [InlineData(true, false, VerificationStatus.Rejected)]
    [InlineData(false, true, VerificationStatus.Contradictory)]
    public void Evaluate_RumorsAndContradictionsAreNeverVerified(
        bool isRumor,
        bool hasContradiction,
        VerificationStatus expected)
    {
        const string url = "https://publisher.example/announcement";
        var research = Research(
            [url],
            sources: [new(url, "Announcement", null)]) with
        {
            IsRumor = isRumor,
            HasMaterialContradiction = hasContradiction
        };

        var decision = VerificationPolicy.Evaluate(
            research,
            [new TrustedSourceDto(url, ReliabilityLevel.Official, true, false)]);

        Assert.Equal(expected, decision.Status);
    }

    [Theory]
    [InlineData("https://publisher.example/news?id=1", "https://publisher.example/news?id=2")]
    [InlineData("https://publisher.example/News/A", "https://publisher.example/news/a")]
    public void Evaluate_DoesNotMixUpSimilarUrls(string real, string invented)
    {
        var research = Research([invented], [new(real, "Real", null), new(invented, "Invented", null)]);

        var decision = VerificationPolicy.Evaluate(
            research,
            [
                new TrustedSourceDto(real, ReliabilityLevel.Official, true, false),
                new TrustedSourceDto(invented, ReliabilityLevel.Low, false, false)
            ]);

        Assert.Equal(VerificationStatus.Rejected, decision.Status);
    }

    [Fact]
    public void ValidateClassification_RejectsUnknownWatchlistMatch()
    {
        var request = new StoryClassificationRequest("News", null, []);
        var response = new StoryClassificationResponse(
            Guid.NewGuid(),
            NewsCategory.NewGame,
            90,
            "Matches a game",
            true);

        Assert.Throws<ArgumentException>(() => AiResponseValidator.ValidateClassification(request, response));
    }

    [Fact]
    public void ValidateResearch_RejectsConfirmedClaimWithoutKnownEvidence()
    {
        var research = new StoryResearchResponse(
            "Summary",
            [new("A confirmed fact", true, ["https://unknown.example/fact"])],
            [new("https://source.example/story", "Source", null)],
            90,
            false,
            false);

        Assert.Throws<ArgumentException>(() => AiResponseValidator.ValidateResearch(research));
    }

    private static StoryResearchResponse Research(
        IReadOnlyCollection<string> claimSources,
        IReadOnlyCollection<ResearchSourceDto> sources)
    {
        return new StoryResearchResponse(
            "A confirmed JRPG announcement.",
            [new("The publisher announced a new game.", true, claimSources)],
            sources,
            95,
            false,
            false);
    }
}
