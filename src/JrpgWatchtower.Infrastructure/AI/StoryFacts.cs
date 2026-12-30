using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using JrpgWatchtower.Application.DTOs;

namespace JrpgWatchtower.Infrastructure.AI;

/// <summary>Prepares confirmed claims for the models that judge a story and write about it.</summary>
internal static partial class StoryFacts
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    // Web search doesn't mark the main news, so then every claim counts as main news.
    public static (string[] MainNews, string[] OtherNews) Split(IEnumerable<ResearchClaimDto> claims)
    {
        var groups = claims.ToLookup(claim => claim.IsMainNews, claim => WebAddress().Replace(claim.Text, string.Empty));
        return groups.Contains(true)
            ? (groups[true].ToArray(), groups[false].ToArray())
            : (groups[false].ToArray(), []);
    }

    public static string Serialize<T>(T data) => JsonSerializer.Serialize(data, SerializerOptions);

    // Models copy web addresses from the facts, and an article with one is refused.
    [GeneratedRegex(@"https?://\S+", RegexOptions.IgnoreCase)]
    private static partial Regex WebAddress();
}
