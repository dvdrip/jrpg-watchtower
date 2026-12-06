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
        if (minimumRelevanceScore is < 0 or > 100 ||
            minimumNewsworthinessScore is < 0 or > 100 ||
            relevanceScore is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(relevanceScore), "Scores and thresholds must be between 0 and 100.");
        }

        if (verification.Status != VerificationStatus.Verified)
        {
            throw new InvalidOperationException("Article generation is blocked until the story is verified.");
        }

        if (!IsEligible(
                editorial,
                minimumRelevanceScore,
                minimumNewsworthinessScore,
                relevanceScore))
        {
            throw new InvalidOperationException("The story does not meet the configured editorial thresholds.");
        }
    }

    public static bool IsEligible(
        EditorialEvaluationResponse editorial,
        int minimumRelevanceScore,
        int minimumNewsworthinessScore,
        int relevanceScore)
    {
        if (minimumRelevanceScore is < 0 or > 100 ||
            minimumNewsworthinessScore is < 0 or > 100 ||
            relevanceScore is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(relevanceScore), "Scores and thresholds must be between 0 and 100.");
        }

        AiResponseValidator.ValidateEditorialEvaluation(editorial);
        return !editorial.IsAlreadyCovered &&
               editorial.DeservesArticle &&
               relevanceScore >= minimumRelevanceScore &&
               editorial.NewsworthinessScore >= minimumNewsworthinessScore;
    }
}
