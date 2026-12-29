using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.Services;

namespace JrpgWatchtower.Infrastructure.AI;

/// <summary>
/// Research without web search. It only confirms what an official post says, and every confirmed claim
/// needs a quote that really is in the post.
/// </summary>
public sealed class OfficialPostResearchService(IStructuredAiClient client) : IStoryResearchService
{
    private const int MinimumQuoteLength = 12;

    private sealed record PostClaim(string Text, string Quote, bool IsConfirmed);

    private sealed record PostReading(
        string Summary,
        IReadOnlyCollection<PostClaim> Claims,
        int ConfidenceScore,
        bool HasMaterialContradiction,
        bool IsRumor);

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
                  "quote": { "type": "string" },
                  "isConfirmed": { "type": "boolean" }
                },
                "required": ["text", "quote", "isConfirmed"],
                "additionalProperties": false
              }
            },
            "confidenceScore": { "type": "integer", "minimum": 0, "maximum": 100 },
            "hasMaterialContradiction": { "type": "boolean" },
            "isRumor": { "type": "boolean" }
          },
          "required": ["summary", "claims", "confidenceScore", "hasMaterialContradiction", "isRumor"],
          "additionalProperties": false
        }
        """)!;

    public async Task<StoryResearchResponse> ResearchAsync(
        StoryResearchRequest request,
        CancellationToken cancellationToken = default)
    {
        var source = new ResearchSourceDto(request.OriginalUrl, request.Title, request.PublishedAt);
        if (!request.IsOfficialPost || string.IsNullOrWhiteSpace(request.Description))
        {
            return new StoryResearchResponse(
                "There is no official text to check this story against.",
                [new ResearchClaimDto(request.Title, false, [])],
                [source],
                0,
                HasMaterialContradiction: false,
                IsRumor: false);
        }

        var (reading, _) = await client.GenerateAsync<PostReading>(
            new AiRequest(
                "The data is a post by the makers of a game. List up to 12 important facts it states, using nothing but the post. For each fact, copy the sentence or phrase that states it into quote, word for word. Set isConfirmed to true only for facts the post states as certain, and to false for hopes, teasers and speculation. Set isRumor only if the post itself says it is unconfirmed. Do not add background knowledge. Resolve words like today with publishedAt, if it is set. Keep the summary under 4000 characters.",
                JsonSerializer.Serialize(new { request.Title, Text = request.Description, request.PublishedAt }),
                "official_post",
                Schema),
            cancellationToken);

        var post = Simplify($"{request.Title}\n{request.Description}");
        var response = new StoryResearchResponse(
            reading.Summary,
            reading.Claims
                .Select(claim =>
                {
                    var isConfirmed = claim.IsConfirmed && IsQuoted(claim.Quote, post);
                    return new ResearchClaimDto(claim.Text, isConfirmed, isConfirmed ? [request.OriginalUrl] : []);
                })
                .ToArray(),
            [source],
            reading.ConfidenceScore,
            reading.HasMaterialContradiction,
            reading.IsRumor);
        AiResponseValidator.ValidateResearch(response);
        return response;
    }

    private static bool IsQuoted(string quote, string post)
    {
        var simplified = Simplify(quote);
        return simplified.Length >= MinimumQuoteLength && post.Contains(simplified, StringComparison.Ordinal);
    }

    // Models often change quote marks, dashes, capitals and line breaks when they copy text.
    private static string Simplify(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (char.IsLetterOrDigit(character))
            {
                result.Append(char.ToLowerInvariant(character));
            }
            else if (result.Length > 0 && result[^1] != ' ')
            {
                result.Append(' ');
            }
        }

        return result.ToString().Trim();
    }
}
