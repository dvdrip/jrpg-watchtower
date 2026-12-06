using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;

namespace JrpgWatchtower.Application.Services;

public sealed class ArticleWritingPipeline(IArticleWritingService writer)
{
    public async Task<ArticleWritingResponse> GenerateAsync(
        string originalTitle,
        StoryResearchResponse research,
        IReadOnlyCollection<TrustedSourceDto> trustedSources,
        EditorialEvaluationResponse editorial,
        int relevanceScore,
        int minimumRelevanceScore,
        int minimumNewsworthinessScore,
        CancellationToken cancellationToken = default)
    {
        var verification = VerificationPolicy.Evaluate(research, trustedSources);
        ArticleGenerationGuard.EnsureEligible(
            verification,
            editorial,
            minimumRelevanceScore,
            minimumNewsworthinessScore,
            relevanceScore);

        var confirmedClaims = research.Claims.Where(claim => claim.IsConfirmed).ToArray();
        var citedUrls = confirmedClaims
            .SelectMany(claim => claim.SupportingSourceUrls)
            .Select(VerificationPolicy.NormalizeSourceUrl)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var verifiedSources = research.Sources
            .Where(source => citedUrls.Contains(VerificationPolicy.NormalizeSourceUrl(source.Url)))
            .ToArray();

        var response = await writer.WriteAsync(
            new VerifiedArticleWritingRequest(
                new ArticleWritingRequest(originalTitle, research.Summary, confirmedClaims, verifiedSources)),
            cancellationToken);

        AiResponseValidator.ValidateArticleWritingResponse(response);
        if (!verifiedSources.Any(source =>
                response.BodyMarkdown.Contains(source.Url, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("The generated article is incomplete or does not cite a verified source.");
        }

        return response;
    }
}
