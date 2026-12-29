using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JrpgWatchtower.Infrastructure.Dashboard;

public sealed record WatchlistTerms(IReadOnlyList<string> Names, IReadOnlyList<string> ExcludedTopics);

/// <summary>
/// Finds stories about watchlist entries by whole words, so the alias "FF" does not match "offer".
/// Source names count too, because a game's own feed often leaves its name out of the title.
/// </summary>
public sealed class WatchlistMatcher
{
    // Japanese, Chinese and Korean text has no reliable spaces, so names in those scripts match anywhere.
    private const string Unspaced =
        @"\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}\p{IsHangulSyllables}";
    private const string WordCharacter = $@"[\p{{L}}\p{{N}}-[{Unspaced}]]";
    private const string Start = $"(?:(?=[{Unspaced}])|(?<!{WordCharacter}))";
    private const string End = $"(?:(?<=[{Unspaced}])|(?!{WordCharacter}))";

    private readonly List<Entry> entries;

    public WatchlistMatcher(IEnumerable<WatchlistTerms> watchlist, IReadOnlyDictionary<Guid, string> sourceNames)
    {
        var sources = sourceNames.ToDictionary(source => source.Key, source => Normalize(source.Value));
        entries = watchlist
            .Select(terms => (Names: ToRegex(terms.Names), Topics: ToRegex(terms.ExcludedTopics)))
            .Where(entry => entry.Names is not null)
            .Select(entry => new Entry(
                entry.Names!,
                entry.Topics,
                sources.Where(source => entry.Names!.IsMatch(source.Value)).Select(source => source.Key).ToHashSet()))
            .ToList();
        MatchingSourceIds = entries.SelectMany(entry => entry.SourceIds).Distinct().ToList();
    }

    public IReadOnlyList<Guid> MatchingSourceIds { get; }

    public bool IsMatch(string title, IEnumerable<Guid> sourceIds)
    {
        var text = Normalize(title);
        return entries.Any(entry =>
            (entry.Names.IsMatch(text) || sourceIds.Any(entry.SourceIds.Contains))
            && entry.Topics?.IsMatch(text) != true);
    }

    private static Regex? ToRegex(IEnumerable<string> terms)
    {
        var patterns = terms.Select(Normalize).Where(term => term.Length > 0).Select(Regex.Escape).ToArray();
        return patterns.Length == 0
            ? null
            : new Regex(
                $"{Start}(?:{string.Join('|', patterns)}){End}",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    // Drops accents and trademark signs, and evens out spaces, apostrophes and dashes.
    private static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        // Runes replace broken characters, such as an emoji cut in half, which Normalize rejects.
        foreach (var character in string.Concat(text.EnumerateRunes()).Normalize(NormalizationForm.FormD))
        {
            if (char.IsWhiteSpace(character))
            {
                if (result.Length > 0 && result[^1] != ' ')
                {
                    result.Append(' ');
                }

                continue;
            }

            switch (char.GetUnicodeCategory(character))
            {
                // The Japanese voicing marks change the letter, so they are not accents.
                case UnicodeCategory.NonSpacingMark when character is not ('\u3099' or '\u309a'):
                    break;
                case UnicodeCategory.OtherSymbol when character is '™' or '®':
                    break;
                case UnicodeCategory.DashPunctuation:
                    result.Append('-');
                    break;
                default:
                    result.Append(character is '’' or '‘' or 'ʼ' ? '\'' : character);
                    break;
            }
        }

        return result.ToString().TrimEnd().Normalize(NormalizationForm.FormC);
    }

    private sealed record Entry(Regex Names, Regex? Topics, HashSet<Guid> SourceIds);
}
