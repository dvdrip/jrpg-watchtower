using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JrpgWatchtower.Infrastructure.Publishing;

public sealed class PublishingProcessor(
    JrpgWatchtowerDbContext dbContext,
    IArticlePublishingService publishingService,
    ILogger<PublishingProcessor> logger) : IPublishingProcessor
{
    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        var pendingArticles = await dbContext.Articles
            .Include(article => article.NewsItem)
            .Include(article => article.Publications)
            .Where(article => article.Status == ArticleStatus.Draft ||
                              article.Status == ArticleStatus.Approved ||
                              article.Status == ArticleStatus.Publishing)
            .Take(10)
            .ToListAsync(cancellationToken);

        foreach (var article in pendingArticles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ProcessArticleAsync(article, cancellationToken);
        }
    }

    private async Task ProcessArticleAsync(
        Article article,
        CancellationToken cancellationToken)
    {
        var publication = article.Publications.FirstOrDefault(item =>
            item.Status == PublicationStatus.Pending ||
            item.Status == PublicationStatus.Failed);

        if (publication is null)
        {
            publication = new Publication
            {
                ArticleId = article.Id,
                Platform = "Substack",
                Status = PublicationStatus.Pending
            };
            dbContext.Publications.Add(publication);
        }

        var job = new ProcessingJob
        {
            NewsItemId = article.NewsItemId,
            JobType = ProcessingJobType.Publication,
            Status = ProcessingJobStatus.Running,
            StartedAt = DateTimeOffset.UtcNow
        };
        dbContext.ProcessingJobs.Add(job);

        try
        {
            PublishingPolicy.EnsureVerified(article.NewsItem.VerificationStatus);

            article.Status = ArticleStatus.Publishing;
            publication.Status = PublicationStatus.Publishing;
            publication.LastError = null;
            await dbContext.SaveChangesAsync(cancellationToken);

            var result = await publishingService.PublishAsync(
                new PublishingRequest(
                    article.Id,
                    article.Title,
                    article.Subtitle,
                    article.BodyMarkdown),
                cancellationToken);

            publication.Status = PublicationStatus.Published;
            publication.ExternalUrl = result.ExternalUrl;
            publication.ExternalPostId = result.ExternalPostId;
            publication.PublishedAt = DateTimeOffset.UtcNow;
            publication.LastError = null;
            article.Status = ArticleStatus.Published;
            article.NewsItem.ProcessingStatus = ProcessingStatus.Published;
            job.Status = ProcessingJobStatus.Succeeded;
            job.CompletedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Publishing failed for article {ArticleId}", article.Id);
            publication.Status = PublicationStatus.Failed;
            publication.LastError = exception.Message[..Math.Min(exception.Message.Length, 4000)];
            article.Status = ArticleStatus.Approved;
            job.Status = ProcessingJobStatus.Failed;
            job.CompletedAt = DateTimeOffset.UtcNow;
            job.ErrorMessage = publication.LastError;
            await dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }
}
