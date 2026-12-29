using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JrpgWatchtower.Infrastructure.Publishing;

public sealed class PublishingProcessor(
    JrpgWatchtowerDbContext dbContext,
    IArticlePublishingService publishingService,
    IOptions<SubstackPublishingOptions> publishingOptions,
    ILogger<PublishingProcessor> logger) : IPublishingProcessor
{
    public const int MaxAttempts = 3;

    private const string ManualCheckAdvice =
        "The article may already be public, so it will not be published again automatically. " +
        "Check Substack; only if the post is not there, set the article back to Approved.";

    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        await FailInterruptedAttemptsAsync(cancellationToken);

        if (!publishingOptions.Value.IsConfigured)
        {
            logger.LogWarning(
                "Publishing is waiting for a valid Substack:NewPostUrl; finished articles remain queued.");
            return;
        }

        var pendingArticles = await dbContext.Articles
            .Include(article => article.NewsItem)
            .Include(article => article.Publications)
            .Where(article => article.Status == ArticleStatus.Draft ||
                              article.Status == ArticleStatus.Approved)
            .Where(article => article.NewsItem.VerificationStatus == VerificationStatus.Verified)
            .Where(article => article.Publications.All(item => item.Status != PublicationStatus.Published))
            .OrderBy(article => article.GeneratedAt)
            .ThenBy(article => article.Id)
            .Take(10)
            .ToListAsync(cancellationToken);

        foreach (var article in pendingArticles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ProcessArticleAsync(article, cancellationToken);
        }
    }

    // Runs never overlap, so anything still Publishing was left behind by an interrupted run.
    private async Task FailInterruptedAttemptsAsync(CancellationToken cancellationToken)
    {
        var interruptedArticles = await dbContext.Articles
            .Include(article => article.Publications)
            .Where(article => article.Status != ArticleStatus.Published)
            .Where(article => article.Status == ArticleStatus.Publishing ||
                              article.Publications.Any(item => item.Status == PublicationStatus.Publishing))
            .ToListAsync(cancellationToken);

        foreach (var article in interruptedArticles)
        {
            const string error = "A publishing attempt was interrupted. " + ManualCheckAdvice;
            logger.LogError("Article {ArticleId}: {Error}", article.Id, error);

            var publications = article.Publications
                .Where(item => item.Status is PublicationStatus.Publishing or PublicationStatus.Pending)
                .ToList();
            if (publications.Count == 0)
            {
                publications.Add(AddPublication(article));
            }

            foreach (var publication in publications)
            {
                publication.Status = PublicationStatus.Failed;
                publication.LastError = error;
            }

            article.Status = ArticleStatus.Failed;

            var openJobs = await dbContext.ProcessingJobs
                .Where(job => job.NewsItemId == article.NewsItemId &&
                              job.JobType == ProcessingJobType.Publication &&
                              job.Status == ProcessingJobStatus.Running)
                .ToListAsync(cancellationToken);
            foreach (var job in openJobs)
            {
                FinishJob(job, ProcessingJobStatus.Failed, error);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task ProcessArticleAsync(
        Article article,
        CancellationToken cancellationToken)
    {
        PublishingPolicy.EnsureVerified(article.NewsItem.VerificationStatus);

        var failedAttempts = await dbContext.ProcessingJobs.CountAsync(
            item => item.NewsItemId == article.NewsItemId &&
                    item.JobType == ProcessingJobType.Publication &&
                    item.Status == ProcessingJobStatus.Failed,
            cancellationToken);

        var publication = article.Publications.FirstOrDefault(item =>
            item.Status is PublicationStatus.Pending or PublicationStatus.Failed)
            ?? AddPublication(article);
        var job = new ProcessingJob
        {
            NewsItemId = article.NewsItemId,
            JobType = ProcessingJobType.Publication,
            Status = ProcessingJobStatus.Running,
            StartedAt = DateTimeOffset.UtcNow
        };
        dbContext.ProcessingJobs.Add(job);

        article.Status = ArticleStatus.Publishing;
        publication.Status = PublicationStatus.Publishing;
        publication.LastError = null;
        await dbContext.SaveChangesAsync(cancellationToken);

        PublishingResult result;
        try
        {
            result = await publishingService.PublishAsync(
                new PublishingRequest(
                    article.Id,
                    article.Title,
                    article.Subtitle,
                    article.BodyMarkdown),
                cancellationToken);
        }
        catch (ArticleNotPublishedException) when (cancellationToken.IsCancellationRequested)
        {
            // A shutdown does not count as a failed attempt.
            article.Status = ArticleStatus.Approved;
            publication.Status = PublicationStatus.Pending;
            FinishJob(job, ProcessingJobStatus.Cancelled, null);
            await dbContext.SaveChangesAsync(CancellationToken.None);
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (ArticleNotPublishedException exception)
        {
            var attempt = failedAttempts + 1;
            var canRetry = attempt < MaxAttempts;
            logger.LogError(
                exception,
                "Publishing attempt {Attempt} of {MaxAttempts} failed for article {ArticleId}",
                attempt,
                MaxAttempts,
                article.Id);
            await RecordFailureAsync(
                article,
                publication,
                job,
                canRetry ? ArticleStatus.Approved : ArticleStatus.Failed,
                canRetry
                    ? exception.Message
                    : $"Gave up after {attempt} failed attempts; nothing was published. " +
                      $"Set the article back to Approved to try once more. Last error: {exception.Message}");
            return;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Publishing article {ArticleId} ended with an unknown outcome and needs a manual check",
                article.Id);
            await RecordFailureAsync(
                article,
                publication,
                job,
                ArticleStatus.Failed,
                $"{ManualCheckAdvice} Error: {exception.Message}");
            return;
        }

        publication.Status = PublicationStatus.Published;
        publication.ExternalUrl = result.ExternalUrl;
        publication.ExternalPostId = result.ExternalPostId;
        publication.PublishedAt = DateTimeOffset.UtcNow;
        article.Status = ArticleStatus.Published;
        article.NewsItem.ProcessingStatus = ProcessingStatus.Published;
        FinishJob(job, ProcessingJobStatus.Succeeded, null);
        logger.LogInformation("Published article {ArticleId} at {Url}", article.Id, result.ExternalUrl);

        // The post is public, so record it even during shutdown.
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    private Publication AddPublication(Article article)
    {
        var publication = new Publication { ArticleId = article.Id, Platform = "Substack" };
        dbContext.Publications.Add(publication);
        return publication;
    }

    private async Task RecordFailureAsync(
        Article article,
        Publication publication,
        ProcessingJob job,
        ArticleStatus articleStatus,
        string error)
    {
        article.Status = articleStatus;
        publication.Status = PublicationStatus.Failed;
        publication.LastError = Truncate(error);
        FinishJob(job, ProcessingJobStatus.Failed, error);
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    private static void FinishJob(ProcessingJob job, ProcessingJobStatus status, string? error)
    {
        job.Status = status;
        job.CompletedAt = DateTimeOffset.UtcNow;
        job.ErrorMessage = error is null ? null : Truncate(error);
    }

    private static string Truncate(string value) => value[..Math.Min(value.Length, 4000)];
}
