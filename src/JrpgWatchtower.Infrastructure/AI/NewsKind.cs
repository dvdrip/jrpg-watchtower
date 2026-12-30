using System.Text.Json.Nodes;

namespace JrpgWatchtower.Infrastructure.AI;

/// <summary>
/// The kind of news a sentence or a story holds. Small models label news well, but give almost
/// everything the same score, so the scores are set here. The order ranks the news in a post.
/// </summary>
internal enum NewsKind
{
    NewGameOrFirstGameplay,
    ReleaseDate,
    MajorUpdateOrExpansion,
    NewLanguageOrPlatform,
    EventOrConcert,
    AwardOrMilestone,
    SaleOrBundle,
    Merchandise,
    PatchOrHotfix,

    // Only for whole stories.
    OtherNews,
    DesignTalkOrFanQuestions,
    NoRealNews,

    // Only for single sentences.
    Context,
    NotNews
}

internal static class NewsKinds
{
    public static readonly NewsKind[] ForSentences =
        [.. Enum.GetValues<NewsKind>().Where(kind => kind is <= NewsKind.PatchOrHotfix or >= NewsKind.Context)];

    public static readonly NewsKind[] ForStories =
        [.. Enum.GetValues<NewsKind>().Where(kind => kind < NewsKind.Context)];

    public static int GetNewsworthiness(NewsKind kind) => kind switch
    {
        NewsKind.NewGameOrFirstGameplay => 95,
        NewsKind.ReleaseDate => 90,
        NewsKind.MajorUpdateOrExpansion => 80,
        NewsKind.NewLanguageOrPlatform or NewsKind.EventOrConcert => 75,
        NewsKind.AwardOrMilestone or NewsKind.OtherNews => 70,
        NewsKind.SaleOrBundle => 40,
        NewsKind.Merchandise or NewsKind.PatchOrHotfix => 35,
        NewsKind.DesignTalkOrFanQuestions => 30,
        _ => 0
    };

    public static JsonObject ToSchema(IEnumerable<NewsKind> kinds) => new()
    {
        ["type"] = "string",
        ["enum"] = new JsonArray([.. kinds.Select(kind => (JsonNode)kind.ToString())])
    };
}
