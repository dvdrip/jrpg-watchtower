using System.Data.Common;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.IntegrationTests.Pipeline;

public class RssDiscoveryServiceTests : PipelineTest
{
    private const string LongDescription =
        "The studio confirmed a new turn-based adventure for next spring, with a demo arriving in January.";

    [SqlFact]
    public async Task CallerCancellationStopsTheRun()
    {
        await SeedAsync(Source("a"), Source("b"));
        using var cancellation = new CancellationTokenSource();
        var provider = new StubProvider(_ =>
        {
            cancellation.Cancel();
            throw new TaskCanceledException();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => DiscoverAsync(provider, token: cancellation.Token));

        Assert.Equal(1, provider.Calls);
    }

    [SqlTheory]
    [InlineData(typeof(TaskCanceledException))]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(InvalidDataException))]
    public async Task FailedDownloadOnlyAffectsItsOwnSource(Type exceptionType)
    {
        await SeedAsync(Source("a"), Source("b"), Source("c"));
        var calls = 0;
        var provider = new StubProvider(feedUrl => ++calls == 2
            ? throw (Exception)Activator.CreateInstance(exceptionType)!
            : [Item(feedUrl + "/story")]);

        Assert.Equal(2, await DiscoverAsync(provider));

        Assert.Equal(3, provider.Calls);
        Assert.Equal(2, await QueryAsync(context =>
            context.NewsSources.CountAsync(source => source.LastCheckedAt != null)));
    }

    [SqlTheory]
    [InlineData(900)]
    [InlineData(3000)]
    public async Task ItemThatCannotBeSavedOnlyAffectsItself(int urlLength)
    {
        await SeedAsync(Source("a"), Source("b"));
        // Random text keeps SQL Server from compressing the key under the index limit.
        var path = string.Concat(Enumerable.Range(0, 100).Select(_ => Guid.NewGuid().ToString("N")));
        var provider = new StubProvider(feedUrl =>
        [
            Item(feedUrl + "/before"),
            Item((feedUrl + "/" + path)[..urlLength]),
            Item(feedUrl + "/after")
        ]);

        Assert.Equal(4, await DiscoverAsync(provider));

        Assert.Equal(
            ["https://a.test/feed/after", "https://a.test/feed/before", "https://b.test/feed/after", "https://b.test/feed/before"],
            await QueryAsync(context => context.NewsItems
                .Select(item => item.NormalizedUrl)
                .OrderBy(url => url)
                .ToArrayAsync()));
        Assert.Equal(2, await QueryAsync(context =>
            context.NewsSources.CountAsync(source => source.LastCheckedAt != null)));
    }

    [SqlTheory]
    [InlineData("https://a\u200D.example/news")]
    [InlineData(null)]
    public async Task UnusableItemOnlyAffectsItself(string? url)
    {
        await SeedAsync(Source("a"));
        var provider = new StubProvider(_ =>
            [Item("https://a.test/before"), url is null ? null! : Item(url), Item("https://a.test/after")]);

        Assert.Equal(2, await DiscoverAsync(provider));
    }

    [SqlFact]
    public async Task FailingDatabaseFailsTheRun()
    {
        await SeedAsync(Source("a"));
        var provider = new StubProvider(_ => [Item("https://a.test/story")]);

        await Assert.ThrowsAnyAsync<DbException>(() => DiscoverAsync(provider, new FailingItemQuery()));
    }

    [SqlFact]
    public async Task ItemSavedByAnotherRunFirstDoesNotStopTheRun()
    {
        await SeedAsync(Source("a"));
        var provider = new StubProvider(_ => [Item("https://a.test/raced"), Item("https://a.test/after")]);
        var competitor = new CompetingInsert(() =>
        {
            var item = NewsItem(ProcessingStatus.Discovered);
            item.NormalizedUrl = "https://a.test/raced";
            return SeedAsync(item);
        });

        Assert.Equal(1, await DiscoverAsync(provider, competitor));

        Assert.Equal(2, await QueryAsync(context => context.NewsItems.CountAsync()));
    }

    [SqlTheory]
    [InlineData("https://shared.test/story", "https://shared.test/story")]
    [InlineData("https://a.test/story", "https://b.test/other")]
    public async Task SecondSourceOfAKnownStoryIsLinkedOnce(string firstUrl, string secondUrl)
    {
        await SeedAsync(Source("a"), Source("b"));
        var provider = new StubProvider(feedUrl =>
            [Item(feedUrl.Contains("a.test") ? firstUrl : secondUrl, LongDescription)]);

        Assert.Equal(1, await DiscoverAsync(provider));
        Assert.Equal(0, await DiscoverAsync(provider));

        Assert.Equal(1, await QueryAsync(context => context.NewsItems.CountAsync()));
        var links = await QueryAsync(context => context.NewsItemSources
            .Include(link => link.NewsSource)
            .OrderBy(link => link.NewsSource.Name)
            .ToListAsync());
        Assert.Collection(
            links,
            link => Assert.Equal(("a", firstUrl), (link.NewsSource.Name, link.SourceUrl)),
            link => Assert.Equal(("b", secondUrl), (link.NewsSource.Name, link.SourceUrl)));
        Assert.All(links, link => Assert.False(link.IsIndependentConfirmation));
    }

    [SqlTheory]
    [InlineData("Weekly news", null)]
    [InlineData("Weekly news", "Read more on our site.")]
    [InlineData("(untitled)", LongDescription)]
    public async Task GenericItemsAtDifferentUrlsStaySeparate(string title, string? description)
    {
        await SeedAsync(Source("a"));
        var provider = new StubProvider(_ =>
        [
            new DiscoveredNewsDto(title, description, "https://a.test/1", null),
            new DiscoveredNewsDto(title, description, "https://a.test/2", null)
        ]);

        Assert.Equal(2, await DiscoverAsync(provider));
    }

    [SqlTheory]
    [InlineData(ProcessingStatus.Ignored, ReliabilityLevel.Official, ProcessingStatus.Discovered)]
    [InlineData(ProcessingStatus.Failed, ReliabilityLevel.Official, ProcessingStatus.Discovered)]
    [InlineData(ProcessingStatus.Ignored, ReliabilityLevel.High, ProcessingStatus.Ignored)]
    [InlineData(ProcessingStatus.Published, ReliabilityLevel.Official, ProcessingStatus.Published)]
    public async Task NewOfficialSourceQueuesARejectedStoryOnce(
        ProcessingStatus status, ReliabilityLevel reliability, ProcessingStatus expected)
    {
        var item = await SeedRejectedStoryAsync(status);
        var source = Source("a");
        source.ReliabilityLevel = reliability;
        await SeedAsync(source);
        var provider = new StubProvider(_ => [Item(item.NormalizedUrl)]);

        await DiscoverAsync(provider);

        Assert.Equal(expected, await StatusAsync());
        Assert.Equal(
            expected != ProcessingStatus.Discovered,
            await QueryAsync(context => context.ResearchReports.AnyAsync()));

        await QueryAsync(context => context.NewsItems.ExecuteUpdateAsync(
            update => update.SetProperty(x => x.ProcessingStatus, ProcessingStatus.Ignored)));
        await DiscoverAsync(provider);
        Assert.Equal(ProcessingStatus.Ignored, await StatusAsync());
    }

    [SqlFact]
    public async Task NewOfficialSourceLeavesAStoryWithAnArticleAlone()
    {
        var item = await SeedRejectedStoryAsync(ProcessingStatus.Failed);
        var source = Source("a");
        source.ReliabilityLevel = ReliabilityLevel.Official;
        await SeedAsync(source, new Article { NewsItemId = item.Id, Title = "Title", BodyMarkdown = "Body" });

        await DiscoverAsync(new StubProvider(_ => [Item(item.NormalizedUrl)]));

        Assert.Equal(ProcessingStatus.Failed, await StatusAsync());
    }

    [SqlFact]
    public async Task FailedRequeueIsTriedAgainByTheNextRun()
    {
        var provider = await SeedNewOfficialSourceAsync();

        await Assert.ThrowsAnyAsync<DbException>(() => DiscoverAsync(provider, new FailingRequeue()));
        Assert.False(await QueryAsync(context => context.NewsItemSources.AnyAsync()));

        await DiscoverAsync(provider);
        Assert.Equal(ProcessingStatus.Discovered, await StatusAsync());
    }

    [SqlFact]
    public async Task StoryRejectedWhileItsOfficialSourceIsSavedCanSeeThatSource()
    {
        var provider = await SeedNewOfficialSourceAsync(ProcessingStatus.Researching);
        var rejection = new ConcurrentRejection(async () =>
        {
            await QueryAsync(context => context.NewsItems.ExecuteUpdateAsync(
                update => update.SetProperty(item => item.ProcessingStatus, ProcessingStatus.Ignored)));
            return await QueryAsync(context => context.NewsItemSources.AnyAsync());
        });

        await DiscoverAsync(provider, rejection);

        Assert.True(await rejection.SawSource!);
    }

    private async Task<StubProvider> SeedNewOfficialSourceAsync(ProcessingStatus status = ProcessingStatus.Ignored)
    {
        var item = await SeedRejectedStoryAsync(status);
        var source = Source("a");
        source.ReliabilityLevel = ReliabilityLevel.Official;
        await SeedAsync(source);
        return new StubProvider(_ => [Item(item.NormalizedUrl)]);
    }

    private async Task<NewsItem> SeedRejectedStoryAsync(ProcessingStatus status)
    {
        var item = NewsItem(status, VerificationStatus.Rejected);
        await SeedAsync(item, new ResearchReport
        {
            NewsItemId = item.Id,
            Summary = "Summary",
            VerificationStatus = VerificationStatus.Rejected
        });
        return item;
    }

    private Task<ProcessingStatus> StatusAsync() =>
        QueryAsync(context => context.NewsItems.Select(item => item.ProcessingStatus).SingleAsync());

    private async Task<int> DiscoverAsync(
        StubProvider provider,
        IInterceptor? interceptor = null,
        CancellationToken token = default)
    {
        var ingested = 0;
        await RunAsync<IRssDiscoveryService>(
            [],
            services =>
            {
                services.AddSingleton<INewsSourceProvider>(provider);
                if (interceptor is not null)
                {
                    services.ConfigureDbContext<JrpgWatchtowerDbContext>(options => options.AddInterceptors(interceptor));
                }
            },
            async service => ingested = await service.DiscoverAsync(token));
        return ingested;
    }

    private static DiscoveredNewsDto Item(string url, string? description = null) =>
        new("Story", description, url, null);

    private static NewsSource Source(string name) => new()
    {
        Name = name,
        WebsiteUrl = $"https://{name}.test",
        FeedUrl = $"https://{name}.test/feed"
    };

    private sealed class StubProvider(Func<string, DiscoveredNewsDto[]> retrieve) : INewsSourceProvider
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyCollection<DiscoveredNewsDto>> RetrieveAsync(
            Guid newsSourceId, string feedUrl, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyCollection<DiscoveredNewsDto>>(retrieve(feedUrl));
        }
    }

    private sealed class FailingItemQuery : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default) =>
            command.CommandText.Contains("[NewsItems]") ? throw new DatabaseDownException() : new(result);
    }

    private sealed class FailingRequeue : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            command.CommandText.Contains("[ProcessingStatus] =") ? throw new DatabaseDownException() : new(result);
    }

    private sealed class ConcurrentRejection(Func<Task<bool>> reject) : DbTransactionInterceptor
    {
        public Task<bool>? SawSource { get; private set; }

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            SawSource ??= reject();
            await Task.Delay(500, cancellationToken);
            return result;
        }
    }

    private sealed class DatabaseDownException : DbException;

    private sealed class CompetingInsert(Func<Task> insert) : SaveChangesInterceptor
    {
        private bool done;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!done)
            {
                done = true;
                await insert();
            }

            return result;
        }
    }
}
