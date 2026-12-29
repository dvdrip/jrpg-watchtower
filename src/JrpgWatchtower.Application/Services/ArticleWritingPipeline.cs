using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Enums;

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

        var reputableUrls = trustedSources
            .Where(source => source.IsPrimarySource || source.Reliability >= ReliabilityLevel.High)
            .Select(source => SourceUrl.Normalize(source.Url))
            .ToHashSet(StringComparer.Ordinal);
        var confirmedClaims = research.Claims
            .Where(claim => claim.IsConfirmed)
            .Select(claim => claim with
            {
                SupportingSourceUrls = claim.SupportingSourceUrls
                    .Where(url => reputableUrls.Contains(SourceUrl.Normalize(url)))
                    .ToArray()
            })
            .ToArray();
        var citedUrls = confirmedClaims
            .SelectMany(claim => claim.SupportingSourceUrls)
            .Select(SourceUrl.Normalize)
            .ToHashSet(StringComparer.Ordinal);
        var verifiedSources = research.Sources
            .Where(source => citedUrls.Contains(SourceUrl.Normalize(source.Url)))
            .ToArray();

        var request = new ArticleWritingRequest(originalTitle, research.Summary, confirmedClaims, verifiedSources);
        try
        {
            return await WriteAsync(request, cancellationToken);
        }
        catch (ArticleLinkException exception)
        {
            return await WriteAsync(request with { PreviousRejection = exception.Message }, cancellationToken);
        }
    }

    private async Task<ArticleWritingResponse> WriteAsync(
        ArticleWritingRequest request,
        CancellationToken cancellationToken)
    {
        var response = await writer.WriteAsync(new VerifiedArticleWritingRequest(request), cancellationToken);
        AiResponseValidator.ValidateArticleWritingResponse(response);
        ArticleLinkPolicy.EnsureOnlyVerifiedLinks(response, request.Sources);
        return response;
    }
}
