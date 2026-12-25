using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Application.Services;

public static class PublishingPolicy
{
    public static void EnsureVerified(VerificationStatus status)
    {
        if (status != VerificationStatus.Verified)
        {
            throw new InvalidOperationException("Publishing is blocked until the article's news is verified.");
        }
    }
}
