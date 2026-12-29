using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.UnitTests.Ai;

public class ArticleWritingPipelineTests
{
    [Fact]
    public async Task GenerateAsync_DoesNotCallWriterForRumor()
    {
        var writer = new StubArticleWriter();
        var pipeline = new ArticleWritingPipeline(writer);
        const string url = "https://publisher.example/announcement";
        var research = Research(url, isRumor: true);

        await Assert.ThrowsAsync<InvalidOperationException>(() => pipeline.GenerateAsync(
            "Announcement",
            research,
            [new TrustedSourceDto(url, ReliabilityLevel.Official, true, false)],
            Editorial(),
            90,
            70,
            65));

        Assert.False(writer.WasCalled);
    }

    [Fact]
    public async Task GenerateAsync_PassesOnlyConfirmedClaimsAndSourcesToWriter()
    {
        var writer = new StubArticleWriter();
        var pipeline = new ArticleWritingPipeline(writer);
        const string url = "https://publisher.example/announcement";

        await pipeline.GenerateAsync(
            "Announcement",
            Research(url, isRumor: false),
            [new TrustedSourceDto(url, ReliabilityLevel.Official, true, false)],
            Editorial(),
            90,
            70,
            65);

        Assert.True(writer.WasCalled);
        Assert.Single(writer.Request!.Content.ConfirmedClaims);
        Assert.Contains(url, writer.Request.Content.Sources.Select(source => source.Url));
    }

    [Fact]
    public async Task GenerateAsync_KeepsUntrustedSourcesFromTheWriter()
    {
        const string url = "https://publisher.example/announcement";
        const string invented = "https://publisher.example/invented";
        var writer = new StubArticleWriter();
        var research = Research(url, isRumor: false) with
        {
            Claims = [new("The publisher announced a new game.", true, [url, invented])],
            Sources = [new(url, "Official announcement", null), new(invented, "Invented", null)]
        };

        await new ArticleWritingPipeline(writer).GenerateAsync(
            "Announcement",
            research,
            [
                new TrustedSourceDto(url, ReliabilityLevel.Official, true, false),
                new TrustedSourceDto(invented, ReliabilityLevel.Low, false, false)
            ],
            Editorial(),
            90,
            70,
            65);

        var content = writer.Request!.Content;
        Assert.Equal([url], content.Sources.Select(source => source.Url));
        Assert.Equal([url], content.ConfirmedClaims.Single().SupportingSourceUrls);
    }

    [Fact]
    public async Task GenerateAsync_AsksOnceMoreWhenTheLinksAreRejected()
    {
        var writer = new StubArticleWriter { ExtraText = attempt => attempt == 1 ? " Famitsu.com reported it." : "" };

        var article = await GenerateAsync(writer);

        Assert.DoesNotContain("Famitsu.com", article.BodyMarkdown);
        Assert.Equal(2, writer.Attempts);
        Assert.Contains("Famitsu.com", writer.Request!.Content.PreviousRejection);
    }

    [Fact]
    public async Task GenerateAsync_FailsWhenTheSecondDraftIsRejectedToo()
    {
        var writer = new StubArticleWriter { ExtraText = _ => " Famitsu.com reported it." };

        await Assert.ThrowsAsync<ArticleLinkException>(() => GenerateAsync(writer));

        Assert.Equal(2, writer.Attempts);
    }

    private static Task<ArticleWritingResponse> GenerateAsync(StubArticleWriter writer)
    {
        const string url = "https://publisher.example/announcement";
        return new ArticleWritingPipeline(writer).GenerateAsync(
            "Announcement",
            Research(url, isRumor: false),
            [new TrustedSourceDto(url, ReliabilityLevel.Official, true, false)],
            Editorial(),
            90,
            70,
            65);
    }

    [Fact]
    public async Task GenerateAsync_RejectsAnOverlongBody()
    {
        var writer = new StubArticleWriter { ExtraText = _ => new string('x', 30_000) };

        await Assert.ThrowsAsync<ArgumentException>(() => GenerateAsync(writer));
    }

    [Fact]
    public async Task GenerateAsync_RejectsASubtitleThatDoesNotFitItsColumn()
    {
        const string url = "https://publisher.example/announcement";
        var pipeline = new ArticleWritingPipeline(new StubArticleWriter { Subtitle = new string('x', 501) });

        await Assert.ThrowsAsync<ArgumentException>(() => pipeline.GenerateAsync(
            "Announcement",
            Research(url, isRumor: false),
            [new TrustedSourceDto(url, ReliabilityLevel.Official, true, false)],
            Editorial(),
            90,
            70,
            65));
    }

    private static StoryResearchResponse Research(string url, bool isRumor)
    {
        return new StoryResearchResponse(
            "A confirmed announcement.",
            [new("The publisher announced a new game.", true, [url])],
            [new(url, "Official announcement", null)],
            95,
            false,
            isRumor);
    }

    private static EditorialEvaluationResponse Editorial()
    {
        return new EditorialEvaluationResponse(90, false, true, "Important news.");
    }

    private sealed class StubArticleWriter : IArticleWritingService
    {
        public string? Subtitle { get; init; }
        public Func<int, string> ExtraText { get; init; } = _ => string.Empty;
        public int Attempts { get; private set; }
        public bool WasCalled { get; private set; }
        public VerifiedArticleWritingRequest? Request { get; private set; }

        public Task<ArticleWritingResponse> WriteAsync(
            VerifiedArticleWritingRequest request,
            CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            Attempts++;
            Request = request;
            var sourceUrl = request.Content.Sources.First().Url;
            return Task.FromResult(new ArticleWritingResponse(
                "A new JRPG announced",
                Subtitle,
                $"The publisher made an announcement. [Source]({sourceUrl}){ExtraText(Attempts)}",
                "test-writer"));
        }
    }
}
