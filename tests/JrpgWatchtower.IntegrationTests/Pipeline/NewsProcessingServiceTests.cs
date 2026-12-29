using System.Net;
using System.Text.Json;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.IntegrationTests.Pipeline;

public class NewsProcessingServiceTests : PipelineTest
{
    private readonly StubAi ai = new();

    [SqlTheory]
    [InlineData(ProcessingStatus.Discovered)]
    [InlineData(ProcessingStatus.Classified)]
    [InlineData(ProcessingStatus.Researching)]
    public async Task UnfinishedItemWithoutAReportStartsOver(ProcessingStatus status)
    {
        var item = await SeedItemAsync(status);

        await RunAsync();

        Assert.Equal(ProcessingStatus.ArticleGenerated, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal(1, ai.Researched);
        Assert.Equal(1, await QueryAsync(context => context.Articles.CountAsync()));
    }

    [SqlTheory]
    [InlineData(ProcessingStatus.ResearchComplete)]
    [InlineData(ProcessingStatus.EditorialEvaluation)]
    [InlineData(ProcessingStatus.ReadyToWrite)]
    public async Task UnfinishedItemWithAReportContinuesFromIt(ProcessingStatus status)
    {
        var item = await SeedItemAsync(status);
        await SeedReportAsync(item, VerificationStatus.Verified);

        await RunAsync();

        Assert.Equal(ProcessingStatus.ArticleGenerated, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal(0, ai.Researched);
        Assert.Equal(1, await QueryAsync(context => context.ResearchReports.CountAsync()));
    }

    [SqlFact]
    public async Task UnverifiedReportIsNotTurnedIntoAnArticle()
    {
        var item = await SeedItemAsync(ProcessingStatus.ResearchComplete);
        await SeedReportAsync(item, VerificationStatus.Rejected);

        await RunAsync();

        Assert.Equal(ProcessingStatus.Ignored, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal(0, ai.Written);
    }

    [SqlFact]
    public async Task VerifiedReportIsCheckedAgainAgainstTheCurrentSources()
    {
        var item = await SeedItemAsync(ProcessingStatus.ReadyToWrite, ReliabilityLevel.High);
        await SeedReportAsync(item, VerificationStatus.Verified);

        await RunAsync();

        Assert.Equal(ProcessingStatus.Failed, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal(0, ai.Written);
    }

    [SqlFact]
    public async Task ExistingArticleIsKept()
    {
        var item = await SeedItemAsync(ProcessingStatus.ReadyToWrite);
        await SeedAsync(new Article { NewsItemId = item.Id, Title = "Existing", BodyMarkdown = "Body" });

        await RunAsync();

        Assert.Equal(ProcessingStatus.ArticleGenerated, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal("Existing", await QueryAsync(context => context.Articles.Select(x => x.Title).SingleAsync()));
    }

    [SqlFact]
    public async Task ItemInterruptedThreeTimesIsGivenUp()
    {
        var item = await SeedItemAsync(ProcessingStatus.Researching);
        ProcessingStatus status;
        var runs = 0;
        do
        {
            runs++;
            await SeedAsync(new ProcessingJob
            {
                NewsItemId = item.Id,
                JobType = ProcessingJobType.Classification,
                Status = ProcessingJobStatus.Running
            });
            using var cancellation = new CancellationTokenSource();
            ai.OnClassify = cancellation.Cancel;
            await Record.ExceptionAsync(() => RunAsync(cancellation.Token));
            status = (await LoadAsync(item.Id)).ProcessingStatus;
        }
        while (status != ProcessingStatus.Failed && runs < 10);

        Assert.Equal(3, runs);
    }

    [SqlFact]
    public async Task UnsavableArticleFailsOnlyItsOwnItem()
    {
        var first = await SeedItemAsync(ProcessingStatus.Discovered);
        var second = NewsItem(ProcessingStatus.Discovered);
        second.DiscoveredAt = first.DiscoveredAt.AddMinutes(1);
        await SeedAsync(second);
        ai.WritingModel = title => title == first.Title ? new string('x', 201) : "stub";

        await RunAsync();

        Assert.Equal(ProcessingStatus.Failed, (await LoadAsync(first.Id)).ProcessingStatus);
        Assert.Equal(ProcessingStatus.ArticleGenerated, (await LoadAsync(second.Id)).ProcessingStatus);
        Assert.Equal(
            ProcessingJobStatus.Failed,
            await QueryAsync(context => context.ProcessingJobs
                .Where(job => job.NewsItemId == first.Id).Select(job => job.Status).SingleAsync()));
    }

    [SqlFact]
    public async Task LongResearchSummaryIsShortenedToFitItsColumn()
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        ai.Summary = new string('x', 9000);

        await RunAsync();

        Assert.Equal(ProcessingStatus.ArticleGenerated, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal(8000, await QueryAsync(context => context.ResearchReports.Select(x => x.Summary.Length).SingleAsync()));
    }

    [SqlTheory]
    [InlineData(false, ProcessingStatus.Ignored)]
    [InlineData(true, ProcessingStatus.ArticleGenerated)]
    public async Task OfficialHostOnlyCountsForUrlsTheSearchReturned(bool foundBySearch, ProcessingStatus expected)
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        const string url = "https://publisher.test/somewhere-else";
        ai.Source = new ResearchSourceDto(url, "Source", null) { FoundBySearch = foundBySearch };

        await RunAsync();

        Assert.Equal(expected, (await LoadAsync(item.Id)).ProcessingStatus);
    }

    [SqlTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UrlIsPrimaryWhenAnyOfItsFeedsIsPrimary(bool primaryFirst)
    {
        var item = NewsItem(ProcessingStatus.Discovered);
        item.OriginalUrl = "https://syndicated.test/story";
        for (var index = 0; index < 2; index++)
        {
            item.Sources.Add(new NewsItemSource
            {
                Id = Guid.Parse($"00000000-0000-0000-0000-00000000000{index + 1}"),
                NewsSource = new NewsSource
                {
                    Name = $"Feed {index}",
                    WebsiteUrl = $"https://feed-{index}.test",
                    ReliabilityLevel = index == 0 == primaryFirst ? ReliabilityLevel.Official : ReliabilityLevel.Medium
                },
                SourceUrl = item.OriginalUrl,
                IsPrimarySource = index == 0 == primaryFirst
            });
        }

        await SeedAsync(
            item,
            new WatchlistEntry { Game = new Game { Title = "Game" }, IsActive = true },
            new NewsSource
            {
                Name = "Publisher",
                WebsiteUrl = "https://publisher.test",
                ReliabilityLevel = ReliabilityLevel.Official
            });
        const string official = "https://publisher.test/news";
        ai.ChangeResearch = research => research with
        {
            Claims = [new ResearchClaimDto("Claim", true, [official, item.OriginalUrl])],
            Sources =
            [
                new ResearchSourceDto(official, "Official", null) { FoundBySearch = true },
                new ResearchSourceDto(item.OriginalUrl, "Story", null)
            ]
        };

        await RunAsync();

        Assert.Equal([official, item.OriginalUrl], ai.WriterSources);
    }

    [SqlTheory]
    [InlineData(false, ProcessingStatus.Ignored)]
    [InlineData(true, ProcessingStatus.ArticleGenerated)]
    public async Task FeedLinkMissingFromTheSearchNeedsAPrimaryFeed(bool isPrimary, ProcessingStatus expected)
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        await SeedAsync(new NewsItemSource
        {
            NewsItemId = item.Id,
            NewsSource = new NewsSource
            {
                Name = "Feed",
                WebsiteUrl = "https://feed.test",
                ReliabilityLevel = isPrimary ? ReliabilityLevel.Official : ReliabilityLevel.Low
            },
            SourceUrl = item.NormalizedUrl,
            IsPrimarySource = isPrimary
        });
        ai.Source = new ResearchSourceDto(item.OriginalUrl, "Source", null);

        await RunAsync();

        Assert.Equal(expected, (await LoadAsync(item.Id)).ProcessingStatus);
    }

    [SqlTheory]
    [InlineData("1", ReliabilityLevel.Official, true, false, ProcessingStatus.ArticleGenerated)]
    [InlineData("1", ReliabilityLevel.Official, true, true, ProcessingStatus.ArticleGenerated)]
    [InlineData("2", ReliabilityLevel.Official, true, true, ProcessingStatus.Ignored)]
    [InlineData("1", ReliabilityLevel.Low, true, true, ProcessingStatus.Ignored)]
    [InlineData("1", ReliabilityLevel.Low, false, true, ProcessingStatus.Ignored)]
    [InlineData("1", ReliabilityLevel.Official, false, true, ProcessingStatus.Ignored)]
    public async Task OfficialFeedVouchesOnlyForItsOwnLink(
        string citedVideo, ReliabilityLevel feed, bool isPrimary, bool foundBySearch, ProcessingStatus expected)
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        await SeedAsync(new NewsItemSource
        {
            NewsItemId = item.Id,
            NewsSource = new NewsSource
            {
                Name = "Channel",
                WebsiteUrl = "https://videos.test/@studio",
                ReliabilityLevel = feed
            },
            SourceUrl = "https://videos.test/watch?v=1",
            IsPrimarySource = isPrimary
        });
        ai.Source = new ResearchSourceDto($"https://videos.test/watch?v={citedVideo}", "Video", null)
        {
            FoundBySearch = foundBySearch
        };

        await RunAsync();

        Assert.Equal(expected, (await LoadAsync(item.Id)).ProcessingStatus);
    }

    [SqlFact]
    public async Task LowFeedGainsNothingFromLinkingToAnOfficialSite()
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        await SeedAsync(new NewsItemSource
        {
            NewsItemId = item.Id,
            NewsSource = new NewsSource
            {
                Name = "Formerly official",
                WebsiteUrl = "https://feed.test",
                ReliabilityLevel = ReliabilityLevel.Low
            },
            SourceUrl = "https://publisher.test/invented",
            IsPrimarySource = true
        });
        ai.Source = new ResearchSourceDto("https://publisher.test/invented", "Source", null);

        await RunAsync();

        Assert.Equal(ProcessingStatus.Ignored, (await LoadAsync(item.Id)).ProcessingStatus);
    }

    [SqlTheory]
    [InlineData("https://videos.test/@studio/1", ProcessingStatus.ArticleGenerated)]
    [InlineData("https://videos.test/@other/1", ProcessingStatus.Ignored)]
    [InlineData("https://publisher.test/fan-forum/1", ProcessingStatus.Ignored)]
    public async Task MostSpecificConfiguredSourceDecidesTheReliability(string url, ProcessingStatus expected)
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        await SeedAsync(
            new NewsSource
            {
                Name = "Studio channel",
                WebsiteUrl = "https://videos.test/@studio",
                ReliabilityLevel = ReliabilityLevel.Official
            },
            new NewsSource
            {
                Name = "Forum",
                WebsiteUrl = "https://publisher.test/fan-forum",
                ReliabilityLevel = ReliabilityLevel.Low
            });
        ai.Source = new ResearchSourceDto(url, "Source", null) { FoundBySearch = true };

        await RunAsync();

        Assert.Equal(expected, (await LoadAsync(item.Id)).ProcessingStatus);
    }

    [SqlFact]
    public async Task OfficialSourceLinkedDuringProcessingIsConsideredByTheNextRun()
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        const string official = "https://publisher.test/official";
        ai.Source = new ResearchSourceDto(official, "Source", null);
        ai.OnClassify = () => SeedAsync(new NewsItemSource
        {
            NewsItemId = item.Id,
            NewsSource = new NewsSource
            {
                Name = "Official",
                WebsiteUrl = "https://feed.test",
                ReliabilityLevel = ReliabilityLevel.Official
            },
            SourceUrl = official,
            IsPrimarySource = true
        }).GetAwaiter().GetResult();
        await RunAsync();
        Assert.Equal(ProcessingStatus.Discovered, (await LoadAsync(item.Id)).ProcessingStatus);

        ai.OnClassify = null;
        await RunAsync();

        Assert.Equal(ProcessingStatus.ArticleGenerated, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal(official, ai.ResearchedUrl);
    }

    [SqlFact]
    public async Task SearchEvidenceSurvivesAnInterruption()
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        ai.Source = new ResearchSourceDto("https://publisher.test/other", "Source", null) { FoundBySearch = true };
        using var cancellation = new CancellationTokenSource();
        ai.OnEvaluate = () =>
        {
            cancellation.Cancel();
            cancellation.Token.ThrowIfCancellationRequested();
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(cancellation.Token));

        ai.OnEvaluate = null;
        await RunAsync();

        Assert.Equal(ProcessingStatus.ArticleGenerated, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal(1, ai.Researched);
    }

    [SqlFact]
    public async Task ArticleWithAnUnverifiedLinkFailsVisibly()
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        ai.ExtraBody = " https://evil.test/";

        await RunAsync();

        Assert.Equal(ProcessingStatus.Failed, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Contains("https://evil.test/", await QueryAsync(context =>
            context.ProcessingJobs.Select(job => job.ErrorMessage).SingleAsync()));
        Assert.False(await QueryAsync(context => context.Articles.AnyAsync()));
    }

    [SqlTheory]
    [InlineData("401", 1)]
    [InlineData("403", 1)]
    [InlineData("404", 1)]
    [InlineData("429", 1)]
    [InlineData("network", 1)]
    [InlineData("503", 2)]
    [InlineData("timeout", 2)]
    public async Task UnavailableServiceNeverFailsAStory(string failure, int callsPerRun)
    {
        await SeedItemAsync(ProcessingStatus.Discovered);
        await SeedAsync(NewsItem(ProcessingStatus.Discovered), NewsItem(ProcessingStatus.Discovered));
        var calls = 0;
        ai.FailClassify = _ =>
        {
            calls++;
            return Failure(failure);
        };

        for (var run = 0; run < 6; run++)
        {
            await RunAsync();
        }

        Assert.Equal(6 * callsPerRun, calls);
        Assert.Equal(3, await CountAsync(ProcessingStatus.Discovered));

        ai.FailClassify = _ => null;
        await RunAsync();
        Assert.Equal(3, await CountAsync(ProcessingStatus.ArticleGenerated));
    }

    [SqlTheory]
    [InlineData("503")]
    [InlineData("timeout")]
    public async Task StoriesThatKeepFailingAreGivenUpWithoutHoldingUpOthers(string failure)
    {
        var first = await SeedItemAsync(ProcessingStatus.Discovered);
        var second = NewsItem(ProcessingStatus.Discovered);
        second.DiscoveredAt = first.DiscoveredAt.AddMinutes(1);
        await SeedAsync(second);
        ai.FailClassify = title => title == first.Title || title == second.Title ? Failure(failure) : null;

        for (var run = 1; run <= 5; run++)
        {
            Assert.Equal(2, await CountAsync(ProcessingStatus.Discovered));
            await SeedAsync(NewsItem(ProcessingStatus.Discovered));
            await RunAsync();
            Assert.Equal(run, await CountAsync(ProcessingStatus.ArticleGenerated));
        }

        Assert.Equal(2, await CountAsync(ProcessingStatus.Failed));
    }

    [SqlFact]
    public async Task OnlyStoryThatAlwaysTimesOutIsGivenUp()
    {
        await SeedItemAsync(ProcessingStatus.Discovered);
        ai.FailClassify = _ => Failure("timeout");

        for (var run = 0; run < 5; run++)
        {
            Assert.Equal(1, await CountAsync(ProcessingStatus.Discovered));
            await RunAsync();
        }

        Assert.Equal(1, await CountAsync(ProcessingStatus.Failed));
    }

    [SqlFact]
    public async Task InterruptedStageIsResumedAfterAnOutage()
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        ai.OnEvaluate = () => throw Failure("503");
        await RunAsync();
        Assert.Equal(ProcessingStatus.EditorialEvaluation, (await LoadAsync(item.Id)).ProcessingStatus);

        ai.OnEvaluate = null;
        await RunAsync();

        Assert.Equal(ProcessingStatus.ArticleGenerated, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal(1, ai.Researched);
    }

    [SqlFact]
    public async Task RejectedRequestFailsOnlyItsStory()
    {
        var first = await SeedItemAsync(ProcessingStatus.Discovered);
        await SeedAsync(NewsItem(ProcessingStatus.Discovered));
        ai.FailClassify = title => title == first.Title ? Failure("400") : null;

        await RunAsync();

        Assert.Equal(ProcessingStatus.Failed, (await LoadAsync(first.Id)).ProcessingStatus);
        Assert.Equal(1, await CountAsync(ProcessingStatus.ArticleGenerated));
    }

    [SqlTheory]
    [InlineData("Game news", 1, new[] { ReliabilityLevel.Official }, true)]
    [InlineData("Game news", 1, new[] { ReliabilityLevel.Official, ReliabilityLevel.Official }, true)]
    [InlineData("Game news", 1, new[] { ReliabilityLevel.Official, ReliabilityLevel.Low }, false)]
    [InlineData("Game news", 1, new[] { ReliabilityLevel.High }, false)]
    [InlineData("Game news", 1, new ReliabilityLevel[0], false)]
    [InlineData("Game news", 15, new[] { ReliabilityLevel.Official }, false)]
    [InlineData("Other news", 1, new[] { ReliabilityLevel.Official }, false)]
    [InlineData("Game merch", 1, new[] { ReliabilityLevel.Official }, false)]
    public async Task FreeAiOnlyGetsRecentOfficialPostsAboutTheWatchlist(
        string title, int ageInDays, ReliabilityLevel[] feeds, bool isProcessed)
    {
        var item = NewsItem(ProcessingStatus.Discovered);
        item.Title = title;
        item.PublishedAt = DateTimeOffset.UtcNow.AddDays(-ageInDays);
        await SeedAsync(item, new WatchlistEntry
        {
            Game = new Game { Title = "Game" },
            IsActive = true,
            ExcludedTopics = { new ExcludedTopic { Topic = "merch" } }
        });
        foreach (var feed in feeds)
        {
            await SeedAsync(new NewsItemSource
            {
                NewsItemId = item.Id,
                NewsSource = new NewsSource
                {
                    Name = $"Feed {Guid.NewGuid()}",
                    WebsiteUrl = "https://feed.test",
                    ReliabilityLevel = feed
                },
                SourceUrl = item.NormalizedUrl,
                IsPrimarySource = feed == ReliabilityLevel.Official
            });
        }

        ai.Source = new ResearchSourceDto(item.OriginalUrl, "Source", null);

        await RunAsync(isFree: true);

        Assert.Equal(
            isProcessed ? ProcessingStatus.ArticleGenerated : ProcessingStatus.Discovered,
            (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal(isProcessed ? 1 : 0, ai.Researched);
        Assert.Equal(isProcessed, ai.WasOfficialPost);
    }

    [SqlFact]
    public async Task FreeAiLeavesStoriesItCannotResearchInTheQueue()
    {
        var item = await SeedItemAsync(ProcessingStatus.Researching);

        await RunAsync(isFree: true);

        Assert.Equal(ProcessingStatus.Researching, (await LoadAsync(item.Id)).ProcessingStatus);
        Assert.Equal(0, ai.Researched);
    }

    [SqlFact]
    public async Task AttemptsCountedBeforeTheMessageChangedStillCount()
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        await SeedAsync(Enumerable.Range(1, 4).Select(day => (object)new ProcessingJob
        {
            NewsItemId = item.Id,
            JobType = ProcessingJobType.Classification,
            Status = ProcessingJobStatus.Failed,
            StartedAt = DateTimeOffset.UtcNow.AddDays(-day),
            ErrorMessage = "OpenAI did not answer for this story: timeout"
        }).ToArray());
        ai.FailClassify = _ => Failure("timeout");

        await RunAsync();

        Assert.Equal(ProcessingStatus.Failed, (await LoadAsync(item.Id)).ProcessingStatus);
    }

    [SqlFact]
    public async Task FreeAiFinishesStoriesThatWereAlreadyResearched()
    {
        var item = await SeedItemAsync(ProcessingStatus.ReadyToWrite);
        await SeedReportAsync(item, VerificationStatus.Verified);

        await RunAsync(isFree: true);

        Assert.Equal(ProcessingStatus.ArticleGenerated, (await LoadAsync(item.Id)).ProcessingStatus);
    }

    private Task<int> CountAsync(ProcessingStatus status) =>
        QueryAsync(context => context.NewsItems.CountAsync(item => item.ProcessingStatus == status));

    private static Exception Failure(string kind) => kind switch
    {
        "network" => new HttpRequestException("connection refused"),
        "timeout" => new TaskCanceledException("timeout"),
        _ => new HttpRequestException("failed", null, (HttpStatusCode)int.Parse(kind))
    };

    [SqlFact]
    public async Task ShutdownCancelsTheJobAndTheNextRunFinishesTheItem()
    {
        var item = await SeedItemAsync(ProcessingStatus.Discovered);
        using var cancellation = new CancellationTokenSource();
        ai.OnClassify = cancellation.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(cancellation.Token));
        Assert.Equal(
            ProcessingJobStatus.Cancelled,
            await QueryAsync(context => context.ProcessingJobs.Select(job => job.Status).SingleAsync()));

        ai.OnClassify = null;
        await RunAsync();
        Assert.Equal(ProcessingStatus.ArticleGenerated, (await LoadAsync(item.Id)).ProcessingStatus);
    }

    private Task RunAsync(CancellationToken token = default, bool isFree = false) =>
        RunAsync<INewsProcessingService>(
            new() { ["OpenAI:ApiKey"] = "unused", ["Gemini:ApiKey"] = isFree ? "unused" : "" },
            services => services
                .AddSingleton<IStoryClassificationService>(ai)
                .AddSingleton<IStoryResearchService>(ai)
                .AddSingleton<IEditorialEvaluationService>(ai)
                .AddSingleton<IArticleWritingService>(ai),
            service => service.ProcessPendingAsync(token));

    private async Task<NewsItem> SeedItemAsync(
        ProcessingStatus status,
        ReliabilityLevel reliability = ReliabilityLevel.Official)
    {
        var item = NewsItem(status);
        await SeedAsync(
            item,
            new WatchlistEntry { Game = new Game { Title = "Game" }, IsActive = true },
            new NewsSource
            {
                Name = "Publisher",
                WebsiteUrl = "https://publisher.test",
                ReliabilityLevel = reliability
            });
        return item;
    }

    private Task SeedReportAsync(NewsItem item, VerificationStatus status)
    {
        var research = StubAi.Research(item.OriginalUrl);
        return SeedAsync(new ResearchReport
        {
            NewsItemId = item.Id,
            Summary = research.Summary,
            ClaimsJson = JsonSerializer.Serialize(research.Claims),
            SupportingSourcesJson = JsonSerializer.Serialize(research.Sources),
            ConfidenceScore = research.ConfidenceScore,
            VerificationStatus = status
        });
    }

    private Task<NewsItem> LoadAsync(Guid id) =>
        QueryAsync(context => context.NewsItems.SingleAsync(item => item.Id == id));

    private sealed class StubAi :
        IStoryClassificationService,
        IStoryResearchService,
        IEditorialEvaluationService,
        IArticleWritingService
    {
        public Action? OnClassify { get; set; }
        public Func<string, Exception?> FailClassify { get; set; } = _ => null;
        public Action? OnEvaluate { get; set; }
        public ResearchSourceDto? Source { get; set; }
        public Func<StoryResearchResponse, StoryResearchResponse> ChangeResearch { get; set; } = research => research;
        public string[] WriterSources { get; private set; } = [];
        public string ExtraBody { get; set; } = string.Empty;
        public Func<string, string> WritingModel { get; set; } = _ => "stub";
        public string Summary { get; set; } = "Summary";
        public int Researched { get; private set; }
        public string? ResearchedUrl { get; private set; }
        public bool WasOfficialPost { get; private set; }
        public int Written { get; private set; }

        public static StoryResearchResponse Research(string url) => new(
            "Summary",
            [new ResearchClaimDto("Claim", true, [url])],
            [new ResearchSourceDto(url, "Source", null) { FoundBySearch = true }],
            90,
            false,
            false);

        public Task<StoryClassificationResponse> ClassifyAsync(
            StoryClassificationRequest request, CancellationToken cancellationToken)
        {
            OnClassify?.Invoke();
            if (FailClassify(request.Title) is { } failure)
            {
                throw failure;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new StoryClassificationResponse(
                request.Watchlist.First().EntryId, NewsCategory.NewGame, 90, "Match", true));
        }

        public Task<StoryResearchResponse> ResearchAsync(
            StoryResearchRequest request, CancellationToken cancellationToken)
        {
            Researched++;
            ResearchedUrl = request.OriginalUrl;
            WasOfficialPost = request.IsOfficialPost;
            var research = Research(Source?.Url ?? request.OriginalUrl) with { Summary = Summary };
            return Task.FromResult(ChangeResearch(Source is null ? research : research with { Sources = [Source] }));
        }

        public Task<EditorialEvaluationResponse> EvaluateAsync(
            EditorialEvaluationRequest request, CancellationToken cancellationToken)
        {
            OnEvaluate?.Invoke();
            return Task.FromResult(new EditorialEvaluationResponse(90, false, true, "Important"));
        }

        public Task<ArticleWritingResponse> WriteAsync(
            VerifiedArticleWritingRequest request, CancellationToken cancellationToken)
        {
            Written++;
            WriterSources = request.Content.Sources.Select(source => source.Url).ToArray();
            return Task.FromResult(new ArticleWritingResponse(
                "Article",
                null,
                $"Body {request.Content.Sources.First().Url}{ExtraBody}",
                WritingModel(request.Content.OriginalTitle)));
        }
    }
}
