namespace JrpgWatchtower.Core.Enums;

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

public enum NewsCategory
{
    Remake,
    Remaster,
    Sequel,
    Prequel,
    NewGame,
    ReleaseDate,
    Localization,
    Port,
    DLC,
    Expansion,
    DeveloperNews,
    Other
}

public enum VerificationStatus
{
    Pending,
    InResearch,
    Verified,
    Rejected,
    Contradictory
}

public enum ProcessingStatus
{
    Discovered,
    Classified,
    Researching,
    ResearchComplete,
    EditorialEvaluation,
    ReadyToWrite,
    ArticleGenerated,
    Publishing,
    Published,
    Failed,
    Ignored
}

public enum ArticleStatus
{
    Draft,
    Approved,
    Publishing,
    Published,
    Rejected,
    Failed
}

public enum PublicationStatus
{
    Pending,
    Publishing,
    Published,
    Failed
}

public enum ProcessingJobType
{
    Discovery,
    Classification,
    Research,
    EditorialEvaluation,
    ArticleWriting,
    Publication
}

public enum ProcessingJobStatus
{
    Pending,
    Running,
    Succeeded,
    Failed,
    Cancelled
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
