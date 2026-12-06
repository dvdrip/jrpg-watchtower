using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Application.Services;

public static class ArticleGenerationGuard
{
    public static void EnsureEligible(
        VerificationDecision verification,
        EditorialEvaluationResponse editorial,
        int minimumRelevanceScore,
        int minimumNewsworthinessScore,
        int relevanceScore)
    {
        if (verification.Status != VerificationStatus.Verified)
        {
            throw new InvalidOperationException("Article generation is blocked until the story is verified.");
        }

        AiResponseValidator.ValidateEditorialEvaluation(editorial);
        if (editorial.IsAlreadyCovered ||
            !editorial.DeservesArticle ||
            relevanceScore < minimumRelevanceScore ||
            editorial.NewsworthinessScore < minimumNewsworthinessScore)
        {
            throw new InvalidOperationException("The story does not meet the configured editorial thresholds.");
        }
    }
}
