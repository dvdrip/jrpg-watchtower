namespace TavernBoard.Core.Enums;

public enum WatchlistPriority
{
    Low = 0,
    Medium = 1,
    High = 2
}

public enum NewsSourceType
{
    Rss = 0,
    Website = 1,
    SearchProvider = 2
}

public enum ReliabilityLevel
{
    Low = 0,
    Medium = 1,
    High = 2,
    Official = 3
}

public enum ReleasePrecision
{
    Unknown,
    Year,
    Quarter,
    Month,
    Day
}

public enum CombatStyle
{
    NotStated,
    TurnBased,
    TacticalTurnBased,
    Action,
    TurnBasedAndAction
}
