using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.Services;

namespace JrpgWatchtower.Infrastructure.AI;

/// <summary>
/// Research without web search. The model only picks sentences from an official post, so every
/// confirmed claim is the publisher's own words.
/// </summary>
public sealed partial class OfficialPostResearchService(IStructuredAiClient client) : IStoryResearchService
{
    // Longer texts are cut off when they are stored.
    private const int MaxStoredLength = 4000;

    private sealed record PostReading(
        IReadOnlyCollection<int> FactSentences,
        int ConfidenceScore,
        bool HasMaterialContradiction,
        bool IsRumor);

    private static readonly JsonNode Schema = JsonNode.Parse(
        """
        {
          "type": "object",
          "properties": {
            "factSentences": { "type": "array", "items": { "type": "integer" } },
            "confidenceScore": { "type": "integer", "minimum": 0, "maximum": 100 },
            "hasMaterialContradiction": { "type": "boolean" },
            "isRumor": { "type": "boolean" }
          },
          "required": ["factSentences", "confidenceScore", "hasMaterialContradiction", "isRumor"],
          "additionalProperties": false
        }
        """)!;

    public async Task<StoryResearchResponse> ResearchAsync(
        StoryResearchRequest request,
        CancellationToken cancellationToken = default)
    {
        var sentences = request.IsOfficialPost ? SplitSentences(request.Description) : [];
        if (sentences.Length == 0)
        {
            return CreateResponse("There is no official text to check this story against.", [], 0);
        }

        var (reading, _) = await client.GenerateAsync<PostReading>(
            new AiRequest(
                "The data is a post by the makers of a game, split into numbered sentences. In factSentences, list the numbers of up to 12 sentences that state the most important news as certain. Also list any sentence needed to understand those correctly, such as one that limits or corrects them. Leave out greetings, jokes, hopes, teasers and speculation; the list may be empty. Set isRumor only if the post itself says its news is unconfirmed, and hasMaterialContradiction only if the post contradicts itself on something important. confidenceScore says how clearly the post states its news.",
                JsonSerializer.Serialize(new
                {
                    request.Title,
                    Sentences = sentences.Select((text, index) => new { Number = index + 1, Text = text })
                }),
                "official_post",
                Schema),
            cancellationToken);

        var facts = reading.FactSentences
            .Where(number => number >= 1 && number <= sentences.Length)
            .Distinct()
            .Order()
            .Select(number => sentences[number - 1])
            .ToArray();
        var response = facts.Length == 0
            ? CreateResponse("The post does not state any news.", [], reading.ConfidenceScore)
            : CreateResponse(string.Join(' ', facts), facts, reading.ConfidenceScore);
        response = response with
        {
            HasMaterialContradiction = reading.HasMaterialContradiction,
            IsRumor = reading.IsRumor
        };
        AiResponseValidator.ValidateResearch(response);
        return response;

        StoryResearchResponse CreateResponse(string summary, string[] confirmed, int confidence) => new(
            summary,
            confirmed.Length == 0
                ? [new ResearchClaimDto(request.Title, false, [])]
                : confirmed.Select(text => new ResearchClaimDto(text, true, [request.OriginalUrl])).ToArray(),
            [new ResearchSourceDto(request.OriginalUrl, request.Title, request.PublishedAt)],
            confidence,
            HasMaterialContradiction: false,
            IsRumor: false);
    }

    private static string[] SplitSentences(string? text)
    {
        text ??= string.Empty;
        var sentences = new List<string>();
        var sentenceStart = 0;
        var paragraphStart = 0;
        foreach (Match end in SentenceEnd().Matches(text))
        {
            var isParagraph = end.Groups["paragraph"].Success;
            if (!isParagraph && IsInsideQuote(text.AsSpan(paragraphStart, end.Index - paragraphStart)))
            {
                continue;
            }

            sentences.Add(text[sentenceStart..end.Index]);
            sentenceStart = end.Index + end.Length;
            paragraphStart = isParagraph ? sentenceStart : paragraphStart;
        }

        // Half a sentence can say the opposite of the whole one.
        if (text.Length < MaxStoredLength)
        {
            sentences.Add(text[sentenceStart..]);
        }

        return sentences
            .Select(sentence => sentence.Trim())
            .Where(sentence => sentence.Any(char.IsLetterOrDigit))
            .ToArray();
    }

    private static bool IsInsideQuote(ReadOnlySpan<char> before) =>
        before.Count('"') % 2 == 1 || before.Count('“') > before.Count('”');

    // Feeds often drop the line break between paragraphs, as in "until May.Next week". Leaving two sentences
    // together is harmless, but cutting one at "vs. Sin", "Nov. 12", a wrapped line or the end of a quote could change what it says.
    [GeneratedRegex("""(?<paragraph>(?<!:\s*)\n\s*\n)|(?<=[.!?…])(?<!\b(?:[Vv]s|Mr|Mrs|Ms|Dr|Jr|Sr|St|No|Vol|Ver|Inc|Ltd|Co|Corp|\p{L})\.)\s+(?![\s\p{Ll}\d])|(?<=\p{Ll}{3}[.!?…]+)(?=\p{Lu})""")]
    private static partial Regex SentenceEnd();
}
