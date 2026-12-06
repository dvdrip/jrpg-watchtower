using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Core.Entities;

public class ResearchReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NewsItemId { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string ClaimsJson { get; set; } = "[]";
    public string SupportingSourcesJson { get; set; } = "[]";
    public int ConfidenceScore { get; set; }
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Pending;
    public DateTimeOffset? ResearchCompletedAt { get; set; }

    public NewsItem NewsItem { get; set; } = null!;
}

public class Article
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NewsItemId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string BodyMarkdown { get; set; } = string.Empty;
    public string WritingModel { get; set; } = string.Empty;
    public DateTimeOffset GeneratedAt { get; set; } = DateTimeOffset.UtcNow;
    public ArticleStatus Status { get; set; } = ArticleStatus.Draft;

    public NewsItem NewsItem { get; set; } = null!;
    public ICollection<Publication> Publications { get; set; } = new List<Publication>();
}

public class Publication
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ArticleId { get; set; }
    public string Platform { get; set; } = "Substack";
    public string? ExternalPostId { get; set; }
    public string? ExternalUrl { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public PublicationStatus Status { get; set; } = PublicationStatus.Pending;
    public string? LastError { get; set; }

    public Article Article { get; set; } = null!;
}

public class ProcessingJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? NewsItemId { get; set; }
    public ProcessingJobType JobType { get; set; }
    public ProcessingJobStatus Status { get; set; } = ProcessingJobStatus.Pending;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }

    public NewsItem? NewsItem { get; set; }
}
