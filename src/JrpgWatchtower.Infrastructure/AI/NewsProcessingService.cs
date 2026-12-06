using System.Text.Json;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.NewsSources;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JrpgWatchtower.Infrastructure.AI;

public sealed class NewsProcessingService(
    JrpgWatchtowerDbContext dbContext,
    IStoryClassificationService classificationService,
    IStoryResearchService researchService,
    IEditorialEvaluationService editorialService,
    ArticleWritingPipeline articleWritingPipeline,
    IOptions<EditorialThresholdOptions> editorialOptions,
    IOptions<OpenAiOptions> openAiOptions,
    ILogger<NewsProcessingService> logger) : INewsProcessingService
{
    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(openAiOptions.Value.ApiKey) &&
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OPENAI_API_KEY")))
        {
            logger.LogWarning("News processing is waiting for OpenAI configuration; discovered stories remain queued.");
            return;
        }

        var pendingItems = await dbContext.NewsItems
            .Include(item => item.Sources)
            .Where(item => item.ProcessingStatus == ProcessingStatus.Discovered)
            .OrderBy(item => item.DiscoveredAt)
            .Take(20)
            .ToListAsync(cancellationToken);

        var watchlistEntries = await dbContext.WatchlistEntries
            .Where(entry => entry.IsActive)
            .Include(entry => entry.Game)
            .Include(entry => entry.Franchise)
            .Include(entry => entry.Aliases)
            .Include(entry => entry.ExcludedTopics)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var newsSources = await dbContext.NewsSources
            .Where(source => source.IsActive)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        foreach (var item in pendingItems)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ProcessItemAsync(item, watchlistEntries, newsSources, cancellationToken);
        }
    }

    private async Task ProcessItemAsync(
        NewsItem item,
        IReadOnlyCollection<WatchlistEntry> watchlistEntries,
        IReadOnlyCollection<NewsSource> newsSources,
        CancellationToken cancellationToken)
    {
        var job = new ProcessingJob
        {
            NewsItemId = item.Id,
            JobType = ProcessingJobType.Classification,
            Status = ProcessingJobStatus.Running,
            StartedAt = DateTimeOffset.UtcNow
        };
        dbContext.ProcessingJobs.Add(job);

        try
        {
            var candidates = watchlistEntries.Select(entry => new WatchlistCandidateDto(
                entry.Id,
                entry.Game?.Title ?? entry.Franchise?.Name ?? string.Empty,
                entry.Aliases.Select(alias => alias.Alias).ToArray(),
                entry.ExcludedTopics.Select(topic => topic.Topic).ToArray())).ToArray();

            var classificationRequest = new StoryClassificationRequest(item.Title, item.Description, candidates);
            var classification = await classificationService.ClassifyAsync(classificationRequest, cancellationToken);
            item.Category = classification.Category;
            item.RelevanceScore = classification.RelevanceScore;
            item.ProcessingStatus = ProcessingStatus.Classified;
            await dbContext.SaveChangesAsync(cancellationToken);

            if (classification.MatchedWatchlistEntryId is null || !classification.WorthResearch)
            {
                item.ProcessingStatus = ProcessingStatus.Ignored;
                Complete(job);
                await dbContext.SaveChangesAsync(cancellationToken);
                return;
            }

            item.ProcessingStatus = ProcessingStatus.Researching;
            await dbContext.SaveChangesAsync(cancellationToken);

            var research = await researchService.ResearchAsync(
                new StoryResearchRequest(item.Title, item.Description, item.OriginalUrl),
                cancellationToken);
            var trustedSources = BuildTrustedSources(research, item, newsSources);
            var verification = VerificationPolicy.Evaluate(research, trustedSources);
            item.VerificationStatus = verification.Status;
            item.ProcessingStatus = ProcessingStatus.ResearchComplete;
            dbContext.ResearchReports.Add(new ResearchReport
            {
                NewsItemId = item.Id,
                Summary = research.Summary,
                ClaimsJson = JsonSerializer.Serialize(research.Claims),
                SupportingSourcesJson = JsonSerializer.Serialize(research.Sources),
                ConfidenceScore = research.ConfidenceScore,
                VerificationStatus = verification.Status,
                ResearchCompletedAt = DateTimeOffset.UtcNow
            });
            await dbContext.SaveChangesAsync(cancellationToken);

            if (verification.Status != VerificationStatus.Verified)
            {
                item.ProcessingStatus = ProcessingStatus.Ignored;
                Complete(job);
                await dbContext.SaveChangesAsync(cancellationToken);
                return;
            }

            item.ProcessingStatus = ProcessingStatus.EditorialEvaluation;
            var editorial = await editorialService.EvaluateAsync(
                new EditorialEvaluationRequest(item.RelevanceScore, research, false),
                cancellationToken);
            if (!ArticleGenerationGuard.IsEligible(
                editorial,
                editorialOptions.Value.MinimumRelevanceScore,
                editorialOptions.Value.MinimumNewsworthinessScore,
                item.RelevanceScore))
            {
                item.ProcessingStatus = ProcessingStatus.Ignored;
                Complete(job);
                await dbContext.SaveChangesAsync(cancellationToken);
                return;
            }

            item.ProcessingStatus = ProcessingStatus.ReadyToWrite;
            var article = await articleWritingPipeline.GenerateAsync(
                item.Title,
                research,
                trustedSources,
                editorial,
                item.RelevanceScore,
                editorialOptions.Value.MinimumRelevanceScore,
                editorialOptions.Value.MinimumNewsworthinessScore,
                cancellationToken);
            dbContext.Articles.Add(new Article
            {
                NewsItemId = item.Id,
                Title = article.Title,
                Subtitle = article.Subtitle,
                BodyMarkdown = article.BodyMarkdown,
                WritingModel = article.WritingModel,
                GeneratedAt = DateTimeOffset.UtcNow,
                Status = ArticleStatus.Draft
            });
            item.ProcessingStatus = ProcessingStatus.ArticleGenerated;
            Complete(job);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "News processing failed for item {NewsItemId}", item.Id);
            item.ProcessingStatus = ProcessingStatus.Failed;
            job.Status = ProcessingJobStatus.Failed;
            job.CompletedAt = DateTimeOffset.UtcNow;
            job.ErrorMessage = exception.Message[..Math.Min(exception.Message.Length, 4000)];
            await dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    private IReadOnlyCollection<TrustedSourceDto> BuildTrustedSources(
        StoryResearchResponse research,
        NewsItem item,
        IReadOnlyCollection<NewsSource> newsSources)
    {
        return research.Sources.Select(researchSource =>
        {
            var host = new Uri(researchSource.Url).IdnHost;
            var configuredSource = newsSources
                .Where(source => Uri.TryCreate(source.WebsiteUrl, UriKind.Absolute, out var website) &&
                                 website.IdnHost.Equals(host, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(source => source.ReliabilityLevel)
                .FirstOrDefault();
            var matchingItemSource = item.Sources.FirstOrDefault(source =>
                NewsMetadataNormalizer.NormalizeUrl(source.SourceUrl)
                    .Equals(NewsMetadataNormalizer.NormalizeUrl(researchSource.Url), StringComparison.OrdinalIgnoreCase));

            return new TrustedSourceDto(
                researchSource.Url,
                configuredSource?.ReliabilityLevel ?? ReliabilityLevel.Low,
                matchingItemSource?.IsPrimarySource == true ||
                    configuredSource?.ReliabilityLevel == ReliabilityLevel.Official,
                matchingItemSource?.IsIndependentConfirmation == true);
        }).ToArray();
    }

    private static void Complete(ProcessingJob job)
    {
        job.Status = ProcessingJobStatus.Succeeded;
        job.CompletedAt = DateTimeOffset.UtcNow;
    }
}
