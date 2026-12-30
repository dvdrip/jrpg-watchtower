using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.Services;

namespace JrpgWatchtower.Infrastructure.AI;

/// <summary>
/// Research without web search. The model only labels the sentences of an official post, so every
/// confirmed claim is the publisher's own words.
/// </summary>
public sealed partial class OfficialPostResearchService(IStructuredAiClient client) : IStoryResearchService
{
    // Longer texts are cut off when they are stored.
    private const int MaxStoredLength = 4000;

    private const int MaxFacts = 10;

    private sealed record PostReading(
        IReadOnlyDictionary<string, NewsKind> Labels,
        int ConfidenceScore,
        bool HasMaterialContradiction,
        bool IsRumor);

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
                "The data is a post by the makers of a game, split into numbered sentences. Label every sentence with the kind of news it states as certain. News is often a passing remark in a longer sentence, so read each one to its end and choose the biggest news in it. NewGameOrFirstGameplay is only for an upcoming game, or for showing its gameplay for the first time, also when that happens at an event. ReleaseDate says when a game or expansion comes out. MajorUpdateOrExpansion is for a big update as a whole. EventOrConcert is for a concert, show or other event and its tickets. AwardOrMilestone includes nominations. PatchOrHotfix is for bug fixes, balance changes and small additions. Context is for a sentence that is needed to understand the news correctly, such as one that limits or corrects it. NotNews is for greetings, thanks, jokes, slogans, hopes, teasers, speculation, stories about the past, answers to fans, and anything written by fans. Set isRumor only if the post itself says its news is unconfirmed, and hasMaterialContradiction only if the post contradicts itself on something important. confidenceScore is a percentage from 0 to 100 for how clearly the post states its news: 90 or more when it is stated outright.",
                JsonSerializer.Serialize(new
                {
                    request.Title,
                    Sentences = sentences.Select((text, index) => new { Number = index + 1, Text = text })
                }),
                "official_post",
                CreateSchema(sentences.Length)),
            cancellationToken);

        var (mainNews, otherNews) = PickFacts(sentences, reading.Labels);
        var response = mainNews.Length == 0
            ? CreateResponse("The post does not state any news.", [], reading.ConfidenceScore)
            : CreateResponse(
                string.Join(' ', mainNews.Concat(otherNews)),
                [.. mainNews.Select(text => CreateFact(text, true)), .. otherNews.Select(text => CreateFact(text, false))],
                reading.ConfidenceScore);
        response = response with
        {
            HasMaterialContradiction = reading.HasMaterialContradiction,
            IsRumor = reading.IsRumor
        };
        AiResponseValidator.ValidateResearch(response);
        return response;

        ResearchClaimDto CreateFact(string text, bool isMainNews) =>
            new(text, true, [request.OriginalUrl]) { IsMainNews = isMainNews };

        StoryResearchResponse CreateResponse(string summary, ResearchClaimDto[] facts, int confidence) => new(
            summary,
            facts.Length == 0 ? [new ResearchClaimDto(request.Title, false, [])] : facts,
            [new ResearchSourceDto(request.OriginalUrl, request.Title, request.PublishedAt) { Publisher = request.Publisher }],
            confidence,
            HasMaterialContradiction: false,
            IsRumor: false);
    }

    // One required label per sentence, because models skip sentences when they may choose which ones to list.
    private static JsonObject CreateSchema(int sentenceCount)
    {
        var numbers = Enumerable.Range(1, sentenceCount).Select(number => number.ToString(CultureInfo.InvariantCulture)).ToArray();
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["labels"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject(numbers.Select(number =>
                        KeyValuePair.Create<string, JsonNode?>(number, NewsKinds.ToSchema(NewsKinds.ForSentences)))),
                    ["required"] = new JsonArray([.. numbers.Select(number => (JsonNode)number)]),
                    ["additionalProperties"] = false
                },
                ["confidenceScore"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0, ["maximum"] = 100 },
                ["hasMaterialContradiction"] = new JsonObject { ["type"] = "boolean" },
                ["isRumor"] = new JsonObject { ["type"] = "boolean" }
            },
            ["required"] = new JsonArray("labels", "confidenceScore", "hasMaterialContradiction", "isRumor"),
            ["additionalProperties"] = false
        };
    }

    private static (string[] MainNews, string[] OtherNews) PickFacts(
        string[] sentences,
        IReadOnlyDictionary<string, NewsKind> labels)
    {
        // A question states nothing, whatever its label says.
        var kinds = sentences
            .Select((text, index) => IsQuestion(text)
                ? NewsKind.NotNews
                : labels.GetValueOrDefault((index + 1).ToString(CultureInfo.InvariantCulture), NewsKind.NotNews))
            .ToArray();
        var news = Enumerable.Range(0, sentences.Length)
            .Where(index => kinds[index] < NewsKind.Context)
            .OrderBy(index => kinds[index])
            .ThenBy(index => index)
            .Take(MaxFacts)
            .ToArray();
        if (news.Length == 0)
        {
            return ([], []);
        }

        // The sentence before the main news often says which game it is about.
        var main = news[0];
        int[] mainNews = main > 0 && kinds[main - 1] != NewsKind.NotNews ? [main, main - 1] : [main];

        // All context stays, because a limit such as "Not on Switch" can be far from the news it limits.
        var otherNews = news
            .Concat(Enumerable.Range(0, sentences.Length).Where(index => kinds[index] == NewsKind.Context))
            .Except(mainNews)
            .Order();
        return (mainNews.Select(index => sentences[index]).ToArray(), otherNews.Select(index => sentences[index]).ToArray());
    }

    private static bool IsQuestion(string sentence) => sentence.TrimEnd('"', '”', '’', '\'', ')').EndsWith('?');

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
