using System.Net;
using System.Text.Json;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Dashboard;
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
    AiSetup aiSetup,
    ILogger<NewsProcessingService> logger) : INewsProcessingService
{
    public const int MaxInterruptions = 3;
    public const int MaxUnansweredAttempts = 5;
    public const int MaxFreeStoryAgeDays = 14;

    // Only failures with this prefix count towards the limit.
    private const string UnansweredPrefix = "The AI did not answer for this story: ";
    private const string OldUnansweredPrefix = "OpenAI did not answer for this story: ";

    private enum Outcome
    {
        Finished,
        TimedOut,
        ServerError,
        ServiceUnavailable
    }

    // Runs never overlap, so anything past Discovered was left behind by an interrupted run.
    private static readonly ProcessingStatus[] UnfinishedStatuses =
    [
        ProcessingStatus.Discovered,
        ProcessingStatus.Classified,
        ProcessingStatus.Researching,
        ProcessingStatus.ResearchComplete,
        ProcessingStatus.EditorialEvaluation,
        ProcessingStatus.ReadyToWrite
    ];

    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        if (!aiSetup.IsConfigured)
        {
            logger.LogWarning(
                "News processing is waiting for an AI: set Gemini:ApiKey, LocalAi:Model or OpenAI:ApiKey. " +
                "Discovered stories remain queued.");
            return;
        }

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
        var pendingItemIds = await GetPendingItemIdsAsync(watchlistEntries, newsSources, cancellationToken);

        var unanswered = new List<(Guid ItemId, Outcome Outcome)>();
        var consecutiveFailures = 0;
        var hasFinishedStory = false;
        foreach (var itemId in pendingItemIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            dbContext.ChangeTracker.Clear();
            var knownSourceIds = await dbContext.NewsItemSources
                .Where(source => source.NewsItemId == itemId)
                .Select(source => source.Id)
                .ToArrayAsync(cancellationToken);
            var outcome = await ProcessItemAsync(itemId, watchlistEntries, newsSources, cancellationToken);
            await RequeueForNewPrimarySourceAsync(itemId, knownSourceIds, cancellationToken);
            if (outcome == Outcome.Finished)
            {
                hasFinishedStory = true;
                consecutiveFailures = 0;
                continue;
            }

            if (outcome == Outcome.ServiceUnavailable)
            {
                break;
            }

            unanswered.Add((itemId, outcome));
            if (++consecutiveFailures == 2)
            {
                break;
            }
        }

        // The story is only to blame if others got through, or if it is alone and timed out.
        if (hasFinishedStory || (pendingItemIds.Count == 1 && unanswered is [(_, Outcome.TimedOut)]))
        {
            foreach (var (itemId, _) in unanswered)
            {
                await CountUnansweredAttemptAsync(itemId, cancellationToken);
            }
        }
    }

    private async Task<List<Guid>> GetPendingItemIdsAsync(
        IReadOnlyCollection<WatchlistEntry> watchlistEntries,
        IReadOnlyCollection<NewsSource> newsSources,
        CancellationToken cancellationToken)
    {
        const int maxItems = 20;
        var pending = dbContext.NewsItems
            .Where(item => UnfinishedStatuses.Contains(item.ProcessingStatus))
            // Stories that were tried before go last, so they can't hold up the others.
            .OrderBy(item => dbContext.ProcessingJobs
                .Where(job => job.NewsItemId == item.Id)
                .Max(job => job.StartedAt))
            .ThenBy(item => item.DiscoveredAt);
        if (!aiSetup.IsFree)
        {
            return await pending.Select(item => item.Id).Take(maxItems).ToListAsync(cancellationToken);
        }

        // The free limits are small, so only stories that can become an article go to the AI.
        // The others stay queued, in case the watchlist or the sources change.
        var oldest = DateTimeOffset.UtcNow.AddDays(-MaxFreeStoryAgeDays);
        var stories = await pending
            .Where(item => item.ProcessingStatus != ProcessingStatus.Discovered ||
                           (item.PublishedAt ?? item.DiscoveredAt) >= oldest)
            .Select(item => new
            {
                item.Id,
                item.Title,
                item.Sources,
                IsResearched = dbContext.ResearchReports.Any(report => report.NewsItemId == item.Id)
            })
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var matcher = new WatchlistMatcher(
            watchlistEntries.Select(entry => new WatchlistTerms(
                [GetName(entry), .. entry.Aliases.Select(alias => alias.Alias)],
                entry.ExcludedTopics.Select(topic => topic.Topic).ToArray())),
            newsSources.ToDictionary(source => source.Id, source => source.Name));
        return stories
            .Where(story => story.IsResearched ||
                            (IsOfficialPost(story.Sources, newsSources) &&
                             matcher.IsMatch(story.Title, story.Sources.Select(source => source.NewsSourceId))))
            .Select(story => story.Id)
            .Take(maxItems)
            .ToList();
    }

    // It is not recorded which source the stored text came from, so all of them must be official.
    private static bool IsOfficialPost(
        IEnumerable<NewsItemSource> itemSources,
        IReadOnlyCollection<NewsSource> newsSources)
    {
        var sources = itemSources.ToArray();
        return sources.Length > 0 && sources.All(itemSource =>
            itemSource.IsPrimarySource &&
            newsSources.Any(source =>
                source.Id == itemSource.NewsSourceId &&
                source.ReliabilityLevel == ReliabilityLevel.Official));
    }

    private static string GetName(WatchlistEntry entry) =>
        entry.Game?.Title ?? entry.Franchise?.Name ?? string.Empty;

    private async Task CountUnansweredAttemptAsync(Guid itemId, CancellationToken cancellationToken)
    {
        dbContext.ChangeTracker.Clear();
        var item = await dbContext.NewsItems.SingleAsync(newsItem => newsItem.Id == itemId, cancellationToken);
        var job = await dbContext.ProcessingJobs
            .Where(existing => existing.NewsItemId == itemId)
            .OrderByDescending(existing => existing.StartedAt)
            .FirstAsync(cancellationToken);
        var attempts = 1 + await dbContext.ProcessingJobs.CountAsync(
            previous => previous.NewsItemId == itemId &&
                        previous.Status == ProcessingJobStatus.Failed &&
                        (previous.ErrorMessage!.StartsWith(UnansweredPrefix) ||
                         previous.ErrorMessage.StartsWith(OldUnansweredPrefix)),
            cancellationToken);

        job.ErrorMessage = Truncate(UnansweredPrefix + job.ErrorMessage);
        if (attempts >= MaxUnansweredAttempts)
        {
            item.ProcessingStatus = ProcessingStatus.Failed;
            logger.LogError("Giving up on item {NewsItemId} after {Attempts} unanswered attempts", itemId, attempts);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    // Discovery can link an official source while the story is being processed.
    private async Task RequeueForNewPrimarySourceAsync(
        Guid itemId,
        Guid[] knownSourceIds,
        CancellationToken cancellationToken)
    {
        if (await dbContext.NewsItemSources.AnyAsync(
                source => source.NewsItemId == itemId &&
                          source.IsPrimarySource &&
                          !knownSourceIds.Contains(source.Id),
                cancellationToken))
        {
            await dbContext.RequeueRejectedStoryAsync(itemId, cancellationToken);
        }
    }

    private async Task<Outcome> ProcessItemAsync(
        Guid itemId,
        IReadOnlyCollection<WatchlistEntry> watchlistEntries,
        IReadOnlyCollection<NewsSource> newsSources,
        CancellationToken cancellationToken)
    {
        var item = await dbContext.NewsItems
            .Include(newsItem => newsItem.Sources)
            .SingleAsync(newsItem => newsItem.Id == itemId, cancellationToken);
        if (!await RecoverInterruptedJobsAsync(item, cancellationToken))
        {
            return Outcome.Finished;
        }

        var job = new ProcessingJob
        {
            NewsItemId = item.Id,
            JobType = ProcessingJobType.Classification,
            Status = ProcessingJobStatus.Running,
            StartedAt = DateTimeOffset.UtcNow
        };
        dbContext.ProcessingJobs.Add(job);

        // Saved first so a crash leaves a Running job behind to count.
        await dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            await ProcessStagesAsync(item, watchlistEntries, newsSources, cancellationToken);
            job.Status = ProcessingJobStatus.Succeeded;
            job.CompletedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            return Outcome.Finished;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await FinishUnsuccessfulJobAsync(item.Id, job.Id, ProcessingJobStatus.Cancelled, null, itemFailed: false);
            throw;
        }
        catch (Exception exception) when (GetServiceFailure(exception) is { } failure)
        {
            logger.LogError(
                exception,
                "The AI did not process item {NewsItemId} ({Failure}); it stays queued",
                item.Id,
                failure);
            await FinishUnsuccessfulJobAsync(
                item.Id,
                job.Id,
                ProcessingJobStatus.Failed,
                exception.Message,
                itemFailed: false);
            return failure;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "News processing failed for item {NewsItemId}", item.Id);
            await FinishUnsuccessfulJobAsync(
                item.Id,
                job.Id,
                ProcessingJobStatus.Failed,
                exception.Message,
                itemFailed: true);
            return Outcome.Finished;
        }
    }

    // Returns null for failures that are about the story itself.
    private static Outcome? GetServiceFailure(Exception exception) => exception switch
    {
        TaskCanceledException => Outcome.TimedOut,
        HttpRequestException { StatusCode: HttpStatusCode.RequestTimeout } => Outcome.TimedOut,
        HttpRequestException { StatusCode: >= HttpStatusCode.InternalServerError } => Outcome.ServerError,
        HttpRequestException
        {
            StatusCode: null or
                HttpStatusCode.Unauthorized or
                HttpStatusCode.Forbidden or
                HttpStatusCode.NotFound or
                HttpStatusCode.TooManyRequests
        } => Outcome.ServiceUnavailable,
        _ => null
    };

    private static string Truncate(string value) => value[..Math.Min(value.Length, 4000)];

    // Returns false once the item has been interrupted too often and is marked as failed.
    private async Task<bool> RecoverInterruptedJobsAsync(NewsItem item, CancellationToken cancellationToken)
    {
        const string interruptedMessage = "Processing was interrupted before it finished.";

        var interruptedJobs = await dbContext.ProcessingJobs
            .Where(job => job.NewsItemId == item.Id &&
                          job.JobType == ProcessingJobType.Classification &&
                          job.Status == ProcessingJobStatus.Running)
            .ToListAsync(cancellationToken);
        if (interruptedJobs.Count == 0)
        {
            return true;
        }

        var interruptions = interruptedJobs.Count + await dbContext.ProcessingJobs.CountAsync(
            job => job.NewsItemId == item.Id &&
                   job.Status == ProcessingJobStatus.Failed &&
                   job.ErrorMessage == interruptedMessage,
            cancellationToken);
        foreach (var job in interruptedJobs)
        {
            job.Status = ProcessingJobStatus.Failed;
            job.CompletedAt = DateTimeOffset.UtcNow;
            job.ErrorMessage = interruptedMessage;
        }

        var canResume = interruptions < MaxInterruptions;
        if (!canResume)
        {
            item.ProcessingStatus = ProcessingStatus.Failed;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogWarning(
            "News item {NewsItemId} was interrupted {Interruptions} time(s); {Action}",
            item.Id,
            interruptions,
            canResume ? "resuming it" : "giving up");
        return canResume;
    }

    private async Task FinishUnsuccessfulJobAsync(
        Guid itemId,
        Guid jobId,
        ProcessingJobStatus status,
        string? error,
        bool itemFailed)
    {
        // Entities that failed to save are still tracked and would fail this save too.
        dbContext.ChangeTracker.Clear();

        var job = await dbContext.ProcessingJobs.SingleAsync(item => item.Id == jobId, CancellationToken.None);
        job.Status = status;
        job.CompletedAt = DateTimeOffset.UtcNow;
        job.ErrorMessage = error is null ? null : Truncate(error);
        if (itemFailed)
        {
            var item = await dbContext.NewsItems.SingleAsync(newsItem => newsItem.Id == itemId, CancellationToken.None);
            item.ProcessingStatus = ProcessingStatus.Failed;
        }

        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    private async Task ProcessStagesAsync(
        NewsItem item,
        IReadOnlyCollection<WatchlistEntry> watchlistEntries,
        IReadOnlyCollection<NewsSource> newsSources,
        CancellationToken cancellationToken)
    {
        // An interrupted run may already have saved the article or the report.
        if (await dbContext.Articles.AnyAsync(article => article.NewsItemId == item.Id, cancellationToken))
        {
            item.ProcessingStatus = ProcessingStatus.ArticleGenerated;
            return;
        }

        var report = await dbContext.ResearchReports
            .AsNoTracking()
            .SingleOrDefaultAsync(existing => existing.NewsItemId == item.Id, cancellationToken);
        StoryResearchResponse? research;
        if (report is not null)
        {
            research = ToResearchResponse(report);
            item.VerificationStatus = report.VerificationStatus;
        }
        else
        {
            research = await ClassifyAndResearchAsync(item, watchlistEntries, newsSources, cancellationToken);
        }

        if (research is null || item.VerificationStatus != VerificationStatus.Verified)
        {
            item.ProcessingStatus = ProcessingStatus.Ignored;
            return;
        }

        item.ProcessingStatus = ProcessingStatus.EditorialEvaluation;
        await dbContext.SaveChangesAsync(cancellationToken);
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
            return;
        }

        item.ProcessingStatus = ProcessingStatus.ReadyToWrite;
        await dbContext.SaveChangesAsync(cancellationToken);

        var article = await articleWritingPipeline.GenerateAsync(
            item.Title,
            research,
            BuildTrustedSources(research, item, newsSources),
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
    }

    // Returns null when the story does not merit research.
    private async Task<StoryResearchResponse?> ClassifyAndResearchAsync(
        NewsItem item,
        IReadOnlyCollection<WatchlistEntry> watchlistEntries,
        IReadOnlyCollection<NewsSource> newsSources,
        CancellationToken cancellationToken)
    {
        var candidates = watchlistEntries.Select(entry => new WatchlistCandidateDto(
            entry.Id,
            GetName(entry),
            entry.Aliases.Select(alias => alias.Alias).ToArray(),
            entry.ExcludedTopics.Select(topic => topic.Topic).ToArray())).ToArray();

        var classification = await classificationService.ClassifyAsync(
            new StoryClassificationRequest(item.Title, item.Description, candidates),
            cancellationToken);
        item.Category = classification.Category;
        item.RelevanceScore = classification.RelevanceScore;
        if (classification.MatchedWatchlistEntryId is null || !classification.WorthResearch)
        {
            return null;
        }

        item.ProcessingStatus = ProcessingStatus.Researching;
        await dbContext.SaveChangesAsync(cancellationToken);

        var primaryUrl = item.Sources
            .Where(source => source.IsPrimarySource)
            .Select(source => source.SourceUrl)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();
        var research = await researchService.ResearchAsync(
            new StoryResearchRequest(item.Title, item.Description, primaryUrl ?? item.OriginalUrl)
            {
                IsOfficialPost = IsOfficialPost(item.Sources, newsSources),
                PublishedAt = item.PublishedAt,
                Publisher = string.Join(", ", newsSources
                    .Where(source => item.Sources.Any(itemSource => itemSource.NewsSourceId == source.Id))
                    .Select(source => source.Name)
                    .Order(StringComparer.Ordinal))
            },
            cancellationToken);
        var verification = VerificationPolicy.Evaluate(
            research,
            BuildTrustedSources(research, item, newsSources));
        item.VerificationStatus = verification.Status;
        item.ProcessingStatus = ProcessingStatus.ResearchComplete;
        dbContext.ResearchReports.Add(new ResearchReport
        {
            NewsItemId = item.Id,
            Summary = research.Summary[..Math.Min(research.Summary.Length, 8000)],
            ClaimsJson = JsonSerializer.Serialize(research.Claims),
            SupportingSourcesJson = JsonSerializer.Serialize(research.Sources),
            ConfidenceScore = research.ConfidenceScore,
            VerificationStatus = verification.Status,
            ResearchCompletedAt = DateTimeOffset.UtcNow
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        return research;
    }

    // The flags aren't stored; a verified report can't have had either of them set.
    private static StoryResearchResponse ToResearchResponse(ResearchReport report) => new(
        report.Summary,
        JsonSerializer.Deserialize<ResearchClaimDto[]>(report.ClaimsJson) ?? [],
        JsonSerializer.Deserialize<ResearchSourceDto[]>(report.SupportingSourcesJson) ?? [],
        report.ConfidenceScore,
        HasMaterialContradiction: false,
        IsRumor: false);

    private IReadOnlyCollection<TrustedSourceDto> BuildTrustedSources(
        StoryResearchResponse research,
        NewsItem item,
        IReadOnlyCollection<NewsSource> newsSources)
    {
        return research.Sources.Select(researchSource =>
        {
            var normalizedUrl = NewsMetadataNormalizer.NormalizeUrl(researchSource.Url);
            var matchingItemSources = item.Sources
                .Where(source => NewsMetadataNormalizer.NormalizeUrl(source.SourceUrl) == normalizedUrl)
                .ToArray();
            var isIndependentConfirmation = matchingItemSources.Any(source => source.IsIndependentConfirmation);

            // An official feed vouches for the exact link it supplied, even outside its WebsiteUrl.
            if (matchingItemSources.Any(itemSource =>
                    itemSource.IsPrimarySource &&
                    newsSources.Any(source =>
                        source.Id == itemSource.NewsSourceId &&
                        source.ReliabilityLevel == ReliabilityLevel.Official)))
            {
                return new TrustedSourceDto(
                    researchSource.Url, ReliabilityLevel.Official, true, isIndependentConfirmation);
            }

            if (!researchSource.FoundBySearch)
            {
                return new TrustedSourceDto(researchSource.Url, ReliabilityLevel.Low, false, false);
            }

            var configuredSource = newsSources
                .Where(source => SourceUrl.IsWithinSite(researchSource.Url, source.WebsiteUrl))
                .OrderByDescending(source => new Uri(source.WebsiteUrl).AbsolutePath.TrimEnd('/').Length)
                .ThenByDescending(source => source.ReliabilityLevel)
                .FirstOrDefault();

            return new TrustedSourceDto(
                researchSource.Url,
                configuredSource?.ReliabilityLevel ?? ReliabilityLevel.Low,
                configuredSource?.ReliabilityLevel == ReliabilityLevel.Official,
                isIndependentConfirmation);
        }).ToArray();
    }
}
