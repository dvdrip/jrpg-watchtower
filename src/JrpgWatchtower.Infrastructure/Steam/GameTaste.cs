namespace JrpgWatchtower.Infrastructure.Steam;

// Scores a game by how many of its tags appear on the games someone likes. Tags that nearly every candidate has count less.
internal sealed class GameTaste
{
    private readonly Dictionary<int, double> weights;

    public GameTaste(IReadOnlyCollection<SteamStoreItem> liked, IReadOnlyCollection<SteamStoreItem> candidates)
    {
        var candidateCounts = CountTags(candidates);
        weights = CountTags(liked).ToDictionary(
            tag => tag.Key,
            tag => (double)tag.Value / liked.Count *
                Math.Log(1 + ((double)candidates.Count / candidateCounts.GetValueOrDefault(tag.Key, 1))));
    }

    public double Score(SteamStoreItem item)
    {
        double sum = 0, squares = 0;
        // Steam lists the most voted tag first.
        foreach (var (index, tag) in (item.Tags ?? []).Index())
        {
            var rank = 1 / (1 + (index * 0.12));
            sum += rank * weights.GetValueOrDefault(tag.TagId);
            squares += rank * rank;
        }

        return squares == 0 ? 0 : sum / Math.Sqrt(squares);
    }

    private static Dictionary<int, int> CountTags(IEnumerable<SteamStoreItem> items) =>
        items.SelectMany(item => (item.Tags ?? []).Select(tag => tag.TagId).Distinct()).CountBy(id => id).ToDictionary();
}
