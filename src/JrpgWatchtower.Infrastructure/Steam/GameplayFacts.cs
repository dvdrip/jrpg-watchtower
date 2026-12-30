using System.Net;
using System.Text.RegularExpressions;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Infrastructure.Steam;

// Reads how a game plays from its Steam tags and store text. What neither of them says stays unstated.
public sealed partial record GameplayFacts(
    CombatStyle Combat,
    bool HasParty,
    string? PartyQuote,
    bool HasTownBuilding,
    string? TownBuildingQuote)
{
    private const int MaxQuoteLength = 300;

    private static readonly string[] TurnBasedTags =
        ["Turn-Based", "Turn-Based Combat", "Turn-Based Tactics", "Turn-Based Strategy"];

    private static readonly string[] ActionTags =
        ["Action RPG", "Hack and Slash", "Souls-like", "Spectacle fighter", "Real-Time"];

    private static readonly string[] TacticalTags =
        ["Tactical RPG", "Strategy RPG", "Grid-Based Movement", "Hex Grid"];

    private static readonly string[] TownTags = ["Base Building", "City Builder", "Colony Sim"];

    public static GameplayFacts Read(IReadOnlySet<string> tags, string summary, string description)
    {
        var sentences = Sentences(description)
            .Where(sentence => !ExtrasRegex().IsMatch(sentence) && !NegatedRegex().IsMatch(sentence))
            .ToList();
        var partyQuote = sentences
            .Select(sentence => (Sentence: sentence, Score: PartyScore(sentence)))
            .Where(item => item.Score > 0)
            .OrderByDescending(item => item.Score)
            .FirstOrDefault().Sentence;
        var townQuote = sentences.FirstOrDefault(TownRegex().IsMatch)
            ?? sentences.FirstOrDefault(TownBuildingRegex().IsMatch);

        return new GameplayFacts(
            ReadCombat(tags, summary, sentences),
            tags.Contains("Party-Based RPG") || sentences.Any(sentence =>
                PartyRegex().IsMatch(sentence) ||
                RecruitRegex().IsMatch(sentence) ||
                RecruitCountRegex().IsMatch(sentence)),
            partyQuote,
            townQuote is not null || TownTags.Any(tags.Contains),
            townQuote);
    }

    private static CombatStyle ReadCombat(IReadOnlySet<string> tags, string summary, List<string> description)
    {
        summary = string.Join(' ', Sentences(summary).Where(sentence => !NegatedRegex().IsMatch(sentence)));
        var turnBased = TurnBasedTags.Any(tags.Contains) || TurnBasedRegex().IsMatch(summary);
        var action = ActionTags.Any(tags.Contains) || ActionRegex().IsMatch(summary);
        return (turnBased, action) switch
        {
            (true, true) => CombatStyle.TurnBasedAndAction,
            // Players add single tags loosely, so one tactical tag is not enough.
            (true, false) when TacticalTags.Count(tags.Contains) >= 2 => CombatStyle.TacticalTurnBased,
            (true, false) => CombatStyle.TurnBased,
            (false, true) => CombatStyle.Action,
            _ when description.Any(TurnBasedRegex().IsMatch) => description.Any(ActionRegex().IsMatch)
                ? CombatStyle.TurnBasedAndAction
                : CombatStyle.TurnBased,
            _ => tags.Contains("Action") ? CombatStyle.Action : CombatStyle.NotStated
        };
    }

    private static int PartyScore(string sentence) =>
        (CharacterCountRegex().IsMatch(sentence) ? 2 : 0) + (RecruitRegex().IsMatch(sentence) ? 1 : 0) +
        (RecruitCountRegex().IsMatch(sentence) ? 2 : 0);

    private static List<string> Sentences(string bbcode)
    {
        var text = BlockTagRegex().Replace(bbcode, "\n");
        text = WebUtility.HtmlDecode(TagRegex().Replace(text, string.Empty));
        return SentenceEndRegex().Split(text)
            .Select(sentence => SpaceRegex().Replace(sentence, " ").Trim(' ', '-', '•', '·', '■', '・', '*', '–'))
            .Where(sentence => sentence.Length is > 0 and <= MaxQuoteLength)
            .ToList();
    }

    [GeneratedRegex(@"\[/?(?:p|h\d|br|list|olist|li|tr|td|th|table|img|video)\b[^\]]*\]|\[/?\*\]", RegexOptions.IgnoreCase)]
    private static partial Regex BlockTagRegex();

    [GeneratedRegex(@"\[/?[a-z][^\]]*\]", RegexOptions.IgnoreCase)]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"(?<=[.!?])\s+|[\r\n]+")]
    private static partial Regex SentenceEndRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceRegex();

    [GeneratedRegex(@"\bturn[- ]based\b", RegexOptions.IgnoreCase)]
    private static partial Regex TurnBasedRegex();

    [GeneratedRegex(@"\breal[- ]time (?:combat|battles?)\b|\baction[- ](?:J?RPG|combat|packed)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ActionRegex();

    [GeneratedRegex(
        @"\b(?:[1-9]\d{0,2}|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|twenty|thirty|dozens?|hundreds?)\b\+?[^.!?]{0,30}\b(?:characters|heroes|companions|allies|stars|protagonists|party members|mercenaries|recruits)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex CharacterCountRegex();

    [GeneratedRegex(
        @"\brecruit(?:s|ed|ing|able)?\b[^.!?,]{0,30}\b(?:characters?|heroes|companions?|allies|mercenaries|members|party|stars|fighters|warriors|adventurers)\b|\b(?:characters|heroes|companions|allies)\b[^.!?,]{0,10}\brecruited\b|\bparty of\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex RecruitRegex();

    [GeneratedRegex(
        @"\b(?:[1-9]\d{0,2}|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|twenty|thirty|dozens?|hundreds?)\b\+? recruitable\b|\brecruit(?:ing)? (?:up to |over |more than |as many as )?(?:[1-9]\d{0,2}|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|twenty|thirty|dozens?|hundreds?)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex RecruitCountRegex();

    [GeneratedRegex(
        @"\bparty members?\b|\byour party\b|\b(?:your|his|her|their) companions\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex PartyRegex();

    [GeneratedRegex(
        @"\b(?:re)?(?:build|building|expand|upgrade|develop|manage|customi[sz]e)(?: up)? (?:your|the|a|an|their|his|her)(?: (?!(?:in|at|and|for|from|to|with|of)\b)[\w'’-]+){0,2} (?:town|village|city|base|castle|headquarters|settlement|homestead|kingdom)\b(?!\s+(?:stats?|attributes?|attack|defen[cs]e|damage|health|speed|power|level|class|skills?|abilit(?:y|ies)|weapons?|characters?|units?|guards?)\b)",
        RegexOptions.IgnoreCase)]
    private static partial Regex TownRegex();

    [GeneratedRegex(@"\b(?:base|town|city|castle)[- ]building\b", RegexOptions.IgnoreCase)]
    private static partial Regex TownBuildingRegex();

    [GeneratedRegex(
        @"\b(?:no|not|without|never|unlike|cannot|forget|\w+n['’]t)\b[^.!?,]{0,25}\b(?:party|companions?|recruit\w*|allies|characters|heroes|turn[- ]based|real[- ]time|action|town|village|city|base|castle)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex NegatedRegex();

    // Store pages list costumes and bonus items that mention characters.
    [GeneratedRegex(@"\b(?:packs?|DLC|outfits?|costumes?|badges?|bonus(?:es)?|edition|pre-?orders?|downloaded)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ExtrasRegex();
}
