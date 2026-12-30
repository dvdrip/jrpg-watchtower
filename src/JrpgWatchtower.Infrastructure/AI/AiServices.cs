using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.Services;

namespace JrpgWatchtower.Infrastructure.AI;

public sealed class AiStoryClassificationService(IStructuredAiClient client) : IStoryClassificationService
{
    private static readonly JsonNode Schema = JsonNode.Parse(
        """
        {
          "type": "object",
          "properties": {
            "matchedWatchlistEntryId": { "type": ["string", "null"] },
            "category": {
              "type": "string",
              "enum": ["Remake", "Remaster", "Sequel", "Prequel", "NewGame", "ReleaseDate", "Localization", "Port", "DLC", "Expansion", "DeveloperNews", "Other"]
            },
            "relevanceScore": { "type": "integer", "minimum": 0, "maximum": 100 },
            "explanation": { "type": "string" },
            "worthResearch": { "type": "boolean" }
          },
          "required": ["matchedWatchlistEntryId", "category", "relevanceScore", "explanation", "worthResearch"],
          "additionalProperties": false
        }
        """)!;

    public async Task<StoryClassificationResponse> ClassifyAsync(
        StoryClassificationRequest request,
        CancellationToken cancellationToken = default)
    {
        var (response, _) = await client.GenerateAsync<StoryClassificationResponse>(
            new AiRequest(
                "Classify the news item against only the supplied watchlist of games. Respect excluded topics. Never invent a watchlist ID. Set worthResearch false when no candidate clearly matches. relevanceScore is a percentage from 0 to 100, not a rating out of 5 or 10: 90 to 100 when the item is mainly about a matched game, series or its makers, 50 to 70 when it only mentions one, and 0 when nothing matches. It measures the match, not how important the news is. Return the best-fitting news category and a concise explanation.",
                JsonSerializer.Serialize(request),
                "story_classification",
                Schema),
            cancellationToken);

        AiResponseValidator.ValidateClassification(request, response);
        return response;
    }
}

public sealed class OpenAiStoryResearchService(OpenAiResponsesClient client) : IStoryResearchService
{
    private static readonly JsonNode Schema = JsonNode.Parse(
        """
        {
          "type": "object",
          "properties": {
            "summary": { "type": "string" },
            "claims": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "text": { "type": "string" },
                  "isConfirmed": { "type": "boolean" },
                  "supportingSourceUrls": { "type": "array", "items": { "type": "string" } }
                },
                "required": ["text", "isConfirmed", "supportingSourceUrls"],
                "additionalProperties": false
              }
            },
            "sources": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "url": { "type": "string" },
                  "title": { "type": "string" },
                  "publishedAt": { "type": ["string", "null"] }
                },
                "required": ["url", "title", "publishedAt"],
                "additionalProperties": false
              }
            },
            "confidenceScore": { "type": "integer", "minimum": 0, "maximum": 100 },
            "hasMaterialContradiction": { "type": "boolean" },
            "isRumor": { "type": "boolean" }
          },
          "required": ["summary", "claims", "sources", "confidenceScore", "hasMaterialContradiction", "isRumor"],
          "additionalProperties": false
        }
        """)!;

    public async Task<StoryResearchResponse> ResearchAsync(
        StoryResearchRequest request,
        CancellationToken cancellationToken = default)
    {
        var (response, searchedUrls) = await client.GenerateWithSourcesAsync<StoryResearchResponse>(
            new AiRequest(
                "Research this RPG or related game news item using web search. Find the original announcement or reporting and independent corroboration. Record source URLs, titles, and publication dates. Separate confirmed facts from speculation. Cite sources for every confirmed claim. Do not treat syndicated copies or sources repeating the same report as independent. Flag rumors and materially contradictory evidence. Never infer facts that the sources do not support. Keep the summary under 4000 characters.",
                JsonSerializer.Serialize(request),
                "story_research",
                Schema),
            enableWebSearch: true,
            cancellationToken);

        AiResponseValidator.ValidateResearch(response);
        return response with
        {
            Sources = response.Sources
                .Select(source => source with
                {
                    FoundBySearch = searchedUrls.Contains(SourceUrl.Normalize(source.Url))
                })
                .ToArray()
        };
    }
}

public sealed class AiEditorialEvaluationService(IStructuredAiClient client) : IEditorialEvaluationService
{
    private sealed record StoryRating(string Explanation, NewsKind Kind, bool IsAlreadyCovered, bool DeservesArticle);

    // The explanation comes first, so the model describes the news before it labels it.
    private static readonly JsonNode Schema = new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["explanation"] = new JsonObject { ["type"] = "string" },
            ["kind"] = NewsKinds.ToSchema(NewsKinds.ForStories),
            ["isAlreadyCovered"] = new JsonObject { ["type"] = "boolean" },
            ["deservesArticle"] = new JsonObject { ["type"] = "boolean" }
        },
        ["required"] = new JsonArray("explanation", "kind", "isAlreadyCovered", "deservesArticle"),
        ["additionalProperties"] = false
    };

    public async Task<EditorialEvaluationResponse> EvaluateAsync(
        EditorialEvaluationRequest request,
        CancellationToken cancellationToken = default)
    {
        var (mainNews, otherNews) = StoryFacts.Split(request.Research.Claims.Where(claim => claim.IsConfirmed));
        var (rating, _) = await client.GenerateAsync<StoryRating>(
            new AiRequest(
                "You are the editor of a news site for fans of RPGs and related games, from JRPGs and CRPGs to indie RPGs and roguelike deckbuilders. Judge mainNews; otherNews is only background. First explain in one or two sentences what is new for players. Then choose the kind that fits mainNews best: NewGameOrFirstGameplay for a new or upcoming game or a gameplay reveal, ReleaseDate, MajorUpdateOrExpansion only for big new content, NewLanguageOrPlatform, EventOrConcert for a concert, show or other event, AwardOrMilestone, SaleOrBundle, Merchandise, PatchOrHotfix for bug fixes, balance changes and small additions, DesignTalkOrFanQuestions for developers explaining past choices or answering questions, OtherNews for important news that fits no other kind, and NoRealNews when nothing new is announced. Set deservesArticle false for trivial updates or stories already covered.",
                StoryFacts.Serialize(new { mainNews, otherNews, request.AlreadyCovered }),
                "editorial_evaluation",
                Schema),
            cancellationToken);

        var response = new EditorialEvaluationResponse(
            NewsKinds.GetNewsworthiness(rating.Kind),
            rating.IsAlreadyCovered,
            rating.DeservesArticle && !rating.IsAlreadyCovered,
            rating.Explanation);
        AiResponseValidator.ValidateEditorialEvaluation(response);
        return response;
    }
}

public sealed class AiArticleWritingService(IStructuredAiClient client) : IArticleWritingService
{
    private sealed record ArticleTextOutput(string Title, string? Subtitle, IReadOnlyCollection<string> Paragraphs);

    private static readonly JsonNode Schema = JsonNode.Parse(
        """
        {
          "type": "object",
          "properties": {
            "title": { "type": "string" },
            "subtitle": { "type": ["string", "null"] },
            "paragraphs": { "type": "array", "items": { "type": "string" }, "minItems": 1, "maxItems": 4 }
          },
          "required": ["title", "subtitle", "paragraphs"],
          "additionalProperties": false
        }
        """)!;

    public async Task<ArticleWritingResponse> WriteAsync(
        VerifiedArticleWritingRequest request,
        CancellationToken cancellationToken = default)
    {
        var content = request.Content;
        var (mainNews, otherNews) = StoryFacts.Split(content.ConfirmedClaims);
        var (output, model) = await client.GenerateAsync<ArticleTextOutput>(
            new AiRequest(
                "Write a short news article for fans of RPGs and related games, in casual, natural English. The title and the first paragraph must be about mainNews. Put otherNews briefly in a later paragraph, or leave it out. Use only the facts in the data, which are confirmed. Do not invent quotes, dates, details, or statements. Write as an outside reporter, in the third person: never write 'we', 'us' or 'our'. In an official post those words mean the studio, so write 'the studio'. Use a studio name only if the data gives it, and never build one from the name of a game. Name the game that mainNews is about. sources lists the page each post appeared on, but its news can be about another game. Give the concrete details: what, when and where. Return one to four short paragraphs of plain text, without headings, lists or bold text. Leave out praise, opinions, advice to buy or play, closing remarks and remarks about why it matters. The site adds the source link itself, so do not mention sources, links or websites, and never write a web address, email address or domain name: write Famitsu, not Famitsu.com. Do not use HTML. If previousRejection is present, it says why an earlier draft was refused; avoid that problem. Do not copy or closely paraphrase the facts. Keep the title and the subtitle under 200 characters each.",
                StoryFacts.Serialize(new
                {
                    // The title of a post is often not about its main news, and models follow it.
                    originalTitle = content.ConfirmedClaims.Any(claim => claim.IsMainNews) ? null : content.OriginalTitle,
                    mainNews,
                    otherNews,
                    sources = content.Sources.Select(source => new
                    {
                        page = source.Publisher ?? source.Title,
                        date = source.PublishedAt?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    }),
                    content.PreviousRejection
                }),
                "article_draft",
                Schema),
            cancellationToken);
        var paragraphs = output.Paragraphs.Where(paragraph => !string.IsNullOrWhiteSpace(paragraph)).ToArray();
        if (paragraphs.Length == 0)
        {
            throw new InvalidOperationException("The generated article has no text.");
        }

        var response = new ArticleWritingResponse(
            output.Title,
            output.Subtitle,
            string.Join("\n\n", [.. paragraphs, FormatSources(content.Sources)]),
            model);
        AiResponseValidator.ValidateArticleWritingResponse(response);
        return response;
    }

    // Labelled with the site, because a page title can hold Markdown or another web address.
    private static string FormatSources(IReadOnlyCollection<ResearchSourceDto> sources)
    {
        var links = sources.Select(source =>
        {
            var url = new Uri(source.Url);
            var site = url.IdnHost.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
                ? url.IdnHost[4..]
                : url.IdnHost;
            return url.AbsoluteUri.AsSpan().ContainsAny('(', ')')
                ? $"[{site}](<{url.AbsoluteUri}>)"
                : $"[{site}]({url.AbsoluteUri})";
        });
        return $"{(sources.Count == 1 ? "Source" : "Sources")}: {string.Join(", ", links)}";
    }
}
