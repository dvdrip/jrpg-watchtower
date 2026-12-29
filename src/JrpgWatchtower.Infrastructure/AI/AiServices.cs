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
                "Classify the news item against only the supplied watchlist of games. Respect excluded topics. Never invent a watchlist ID. Set worthResearch false when no candidate clearly matches. Return the best-fitting news category and a concise explanation.",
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
    private static readonly JsonNode Schema = JsonNode.Parse(
        """
        {
          "type": "object",
          "properties": {
            "newsworthinessScore": { "type": "integer", "minimum": 0, "maximum": 100 },
            "isAlreadyCovered": { "type": "boolean" },
            "deservesArticle": { "type": "boolean" },
            "explanation": { "type": "string" }
          },
          "required": ["newsworthinessScore", "isAlreadyCovered", "deservesArticle", "explanation"],
          "additionalProperties": false
        }
        """)!;

    public async Task<EditorialEvaluationResponse> EvaluateAsync(
        EditorialEvaluationRequest request,
        CancellationToken cancellationToken = default)
    {
        var (response, _) = await client.GenerateAsync<EditorialEvaluationResponse>(
            new AiRequest(
                "Assess importance to fans of RPGs and related games, from JRPGs and CRPGs to indie RPGs and roguelike deckbuilders, relevance, whether the story is already covered, and whether it merits a standalone news article. Score newsworthiness from 0 to 100. Do not recommend trivial updates or stories already covered.",
                JsonSerializer.Serialize(request),
                "editorial_evaluation",
                Schema),
            cancellationToken);

        AiResponseValidator.ValidateEditorialEvaluation(response);
        return response;
    }
}

public sealed class AiArticleWritingService(IStructuredAiClient client) : IArticleWritingService
{
    private sealed record ArticleTextOutput(string Title, string? Subtitle, string BodyMarkdown);

    private static readonly JsonNode Schema = JsonNode.Parse(
        """
        {
          "type": "object",
          "properties": {
            "title": { "type": "string" },
            "subtitle": { "type": ["string", "null"] },
            "bodyMarkdown": { "type": "string" }
          },
          "required": ["title", "subtitle", "bodyMarkdown"],
          "additionalProperties": false
        }
        """)!;

    public async Task<ArticleWritingResponse> WriteAsync(
        VerifiedArticleWritingRequest request,
        CancellationToken cancellationToken = default)
    {
        var (output, model) = await client.GenerateAsync<ArticleTextOutput>(
            new AiRequest(
                "Write original RPG and related game news in casual, natural English for enthusiasts. Use only the supplied confirmed claims. Do not invent quotes, dates, details, or statements; avoid clickbait and generic AI introductions. Explain why the news matters, distinguish facts from interpretation, and link to supplied sources. Write links only as Markdown links to the URLs in Sources. Outside those link targets, never write a web address, email address or domain name: write Famitsu, not Famitsu.com. Do not use HTML or put links in the title or subtitle. If PreviousRejection is set, it says why an earlier draft was refused; avoid that problem. Do not copy or closely paraphrase source articles. Keep the title and the subtitle under 200 characters each.",
                JsonSerializer.Serialize(request.Content),
                "article_draft",
                Schema),
            cancellationToken);
        var response = new ArticleWritingResponse(output.Title, output.Subtitle, output.BodyMarkdown, model);

        AiResponseValidator.ValidateArticleWritingResponse(response);
        return response;
    }
}
