using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.UnitTests.Ai;

public class ArticleGenerationGuardTests
{
    [Fact]
    public void EnsureEligible_RejectsUnverifiedStory()
    {
        var verification = new VerificationDecision(VerificationStatus.Rejected, "Unverified");

        Assert.Throws<InvalidOperationException>(() => ArticleGenerationGuard.EnsureEligible(
            verification,
            EligibleEditorial(),
            70,
            65,
            90));
    }

    [Fact]
    public void EnsureEligible_RejectsStoryBelowThreshold()
    {
        var verification = new VerificationDecision(VerificationStatus.Verified, "Verified");

        Assert.Throws<InvalidOperationException>(() => ArticleGenerationGuard.EnsureEligible(
            verification,
            EligibleEditorial(),
            70,
            65,
            69));
    }

    [Fact]
    public void EnsureEligible_AllowsVerifiedNewsworthyStory()
    {
        var verification = new VerificationDecision(VerificationStatus.Verified, "Verified");

        ArticleGenerationGuard.EnsureEligible(
            verification,
            EligibleEditorial(),
            70,
            65,
            90);
    }

    private static EditorialEvaluationResponse EligibleEditorial()
    {
        return new EditorialEvaluationResponse(80, false, true, "Important announcement.");
    }
}
