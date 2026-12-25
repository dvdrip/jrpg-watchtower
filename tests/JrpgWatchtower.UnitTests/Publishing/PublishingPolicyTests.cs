using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.UnitTests.Publishing;

public class PublishingPolicyTests
{
    [Fact]
    public void EnsureVerified_AllowsVerifiedArticles()
    {
        PublishingPolicy.EnsureVerified(VerificationStatus.Verified);
    }

    [Theory]
    [InlineData(VerificationStatus.Pending)]
    [InlineData(VerificationStatus.InResearch)]
    [InlineData(VerificationStatus.Rejected)]
    [InlineData(VerificationStatus.Contradictory)]
    public void EnsureVerified_BlocksNonVerifiedArticles(VerificationStatus status)
    {
        Assert.Throws<InvalidOperationException>(() =>
            PublishingPolicy.EnsureVerified(status));
    }
}
