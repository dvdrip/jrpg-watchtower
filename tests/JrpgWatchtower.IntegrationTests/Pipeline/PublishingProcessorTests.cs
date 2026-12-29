using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.IntegrationTests.Pipeline;

public class PublishingProcessorTests : PipelineTest
{
    private const string PostUrl = "https://publication.test/p/story";
    private readonly StubPublisher publisher = new();

    [SqlFact]
    public async Task PublishesAVerifiedArticleOnce()
    {
        var article = await SeedArticleAsync();

        await RunAsync();
        await RunAsync();

        var saved = await LoadAsync(article.Id);
        Assert.Single(publisher.Published);
        Assert.Equal(ArticleStatus.Published, saved.Status);
        Assert.Equal(PostUrl, Assert.Single(saved.Publications).ExternalUrl);
    }

    [SqlFact]
    public async Task InterruptedAttemptIsFailedAndNeverRepeated()
    {
        var article = await SeedArticleAsync(ArticleStatus.Publishing, PublicationStatus.Publishing);
        await SeedAsync(new ProcessingJob
        {
            NewsItemId = article.NewsItemId,
            JobType = ProcessingJobType.Publication,
            Status = ProcessingJobStatus.Running
        });

        await RunAsync();
        await RunAsync();

        var saved = await LoadAsync(article.Id);
        Assert.Empty(publisher.Published);
        Assert.Equal(ArticleStatus.Failed, saved.Status);
        var publication = Assert.Single(saved.Publications);
        Assert.Equal(PublicationStatus.Failed, publication.Status);
        Assert.Contains("Check Substack", publication.LastError);
        Assert.Equal([ProcessingJobStatus.Failed], await JobStatusesAsync());
    }

    [SqlFact]
    public async Task UnknownOutcomeIsFailedAndNeverRepeated()
    {
        var article = await SeedArticleAsync();
        publisher.Exception = new InvalidOperationException("no post address appeared");

        await RunAsync();
        await RunAsync();

        var saved = await LoadAsync(article.Id);
        Assert.Single(publisher.Published);
        Assert.Equal(ArticleStatus.Failed, saved.Status);
        Assert.Contains("no post address appeared", Assert.Single(saved.Publications).LastError);
    }

    [SqlFact]
    public async Task FailureBeforeTheFinalClickIsRetriedThreeTimes()
    {
        var article = await SeedArticleAsync();
        publisher.Exception = new ArticleNotPublishedException("not logged in");

        await RunAsync();
        Assert.Equal(ArticleStatus.Approved, (await LoadAsync(article.Id)).Status);
        for (var run = 0; run < 4; run++)
        {
            await RunAsync();
        }

        var saved = await LoadAsync(article.Id);
        Assert.Equal(3, publisher.Published.Count);
        Assert.Equal(ArticleStatus.Failed, saved.Status);
        Assert.Contains("Gave up after 3", Assert.Single(saved.Publications).LastError);
    }

    [SqlFact]
    public async Task ShutdownBeforeTheFinalClickLeavesTheArticleQueued()
    {
        var article = await SeedArticleAsync();
        using var cancellation = new CancellationTokenSource();
        publisher.Exception = new ArticleNotPublishedException("stopped");
        publisher.OnPublish = cancellation.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(token: cancellation.Token));

        Assert.Equal(ArticleStatus.Approved, (await LoadAsync(article.Id)).Status);
        Assert.Equal([ProcessingJobStatus.Cancelled], await JobStatusesAsync());
    }

    [SqlFact]
    public async Task ShutdownAfterPublishingStillRecordsThePost()
    {
        var article = await SeedArticleAsync();
        using var cancellation = new CancellationTokenSource();
        publisher.OnPublish = cancellation.Cancel;

        await RunAsync(token: cancellation.Token);

        Assert.Equal(ArticleStatus.Published, (await LoadAsync(article.Id)).Status);
    }

    [SqlFact]
    public async Task MissingSubstackConfigurationLeavesArticlesQueued()
    {
        var article = await SeedArticleAsync();

        await RunAsync(newPostUrl: "");

        Assert.Empty(publisher.Published);
        Assert.Equal(ArticleStatus.Draft, (await LoadAsync(article.Id)).Status);
        Assert.Empty(await JobStatusesAsync());
    }

    [SqlFact]
    public async Task UnverifiedArticleIsNotAttempted()
    {
        var article = await SeedArticleAsync(verification: VerificationStatus.Rejected);

        await RunAsync();

        Assert.Empty(publisher.Published);
        Assert.Equal(ArticleStatus.Draft, (await LoadAsync(article.Id)).Status);
        Assert.Empty(await JobStatusesAsync());
    }

    [SqlFact]
    public async Task OldestTenArticlesGoFirst()
    {
        var now = DateTimeOffset.UtcNow;
        for (var age = 1; age <= 12; age++)
        {
            await SeedArticleAsync(title: $"{age}", generatedAt: now.AddHours(-age));
        }

        await RunAsync();

        Assert.Equal(["12", "11", "10", "9", "8", "7", "6", "5", "4", "3"], publisher.Published);
    }

    private Task RunAsync(
        string newPostUrl = "https://publication.test/publish/post",
        CancellationToken token = default) =>
        RunAsync<IPublishingProcessor>(
            new() { ["Substack:NewPostUrl"] = newPostUrl },
            services => services.AddSingleton<IArticlePublishingService>(publisher),
            processor => processor.ProcessPendingAsync(token));

    private async Task<Article> SeedArticleAsync(
        ArticleStatus status = ArticleStatus.Draft,
        PublicationStatus? publicationStatus = null,
        VerificationStatus verification = VerificationStatus.Verified,
        string title = "Story",
        DateTimeOffset? generatedAt = null)
    {
        var article = new Article
        {
            NewsItem = NewsItem(ProcessingStatus.ArticleGenerated, verification),
            Title = title,
            BodyMarkdown = "Body",
            Status = status,
            GeneratedAt = generatedAt ?? DateTimeOffset.UtcNow
        };
        if (publicationStatus is { } value)
        {
            article.Publications.Add(new Publication { Status = value });
        }

        await SeedAsync(article);
        return article;
    }

    private Task<Article> LoadAsync(Guid id) => QueryAsync(context =>
        context.Articles.Include(article => article.Publications).SingleAsync(article => article.Id == id));

    private Task<ProcessingJobStatus[]> JobStatusesAsync() => QueryAsync(context =>
        context.ProcessingJobs.Select(job => job.Status).ToArrayAsync());

    private sealed class StubPublisher : IArticlePublishingService
    {
        public List<string> Published { get; } = [];
        public Exception? Exception { get; set; }
        public Action? OnPublish { get; set; }

        public Task<PublishingResult> PublishAsync(
            PublishingRequest request,
            CancellationToken cancellationToken = default)
        {
            Published.Add(request.Title);
            OnPublish?.Invoke();
            return Exception is null
                ? Task.FromResult(new PublishingResult(PostUrl, null))
                : Task.FromException<PublishingResult>(Exception);
        }
    }
}
