using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Core.Entities;

public class NewsSource
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string WebsiteUrl { get; set; } = string.Empty;
    public string? FeedUrl { get; set; }
    public NewsSourceType SourceType { get; set; }
    public bool IsActive { get; set; } = true;
    public ReliabilityLevel ReliabilityLevel { get; set; } = ReliabilityLevel.Medium;
    public DateTimeOffset? LastCheckedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class NewsItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string OriginalUrl { get; set; } = string.Empty;
    public string NormalizedUrl { get; set; } = string.Empty;
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset DiscoveredAt { get; set; } = DateTimeOffset.UtcNow;
    public string ContentHash { get; set; } = string.Empty;
    public NewsCategory Category { get; set; } = NewsCategory.Other;
    public int RelevanceScore { get; set; }
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Pending;
    public ProcessingStatus ProcessingStatus { get; set; } = ProcessingStatus.Discovered;
    public bool IsDuplicate { get; set; }
    public Guid? DuplicateOfNewsItemId { get; set; }

    public NewsItem? DuplicateOf { get; set; }
    public ICollection<NewsItemSource> Sources { get; set; } = new List<NewsItemSource>();
}

public class NewsItemSource
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NewsItemId { get; set; }
    public Guid NewsSourceId { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public string? SourceTitle { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public bool IsPrimarySource { get; set; }
    public bool IsIndependentConfirmation { get; set; }

    public NewsItem NewsItem { get; set; } = null!;
    public NewsSource NewsSource { get; set; } = null!;
}
