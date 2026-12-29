using System.ComponentModel.DataAnnotations;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Application.DTOs;

public sealed record NewsSourceDto(
    Guid Id,
    string Name,
    string WebsiteUrl,
    string? FeedUrl,
    NewsSourceType SourceType,
    bool IsActive,
    ReliabilityLevel ReliabilityLevel,
    DateTimeOffset? LastCheckedAt,
    DateTimeOffset CreatedAt);

public abstract record NewsSourceRequest : IValidatableObject
{
    [Required]
    public string? Name { get; init; }

    [Required]
    public string? WebsiteUrl { get; init; }

    public string? FeedUrl { get; init; }

    [Required]
    [EnumDataType(typeof(NewsSourceType))]
    public NewsSourceType? SourceType { get; init; }

    [Required]
    [EnumDataType(typeof(ReliabilityLevel))]
    public ReliabilityLevel? ReliabilityLevel { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        List<ValidationResult> errors =
        [
            .. RequestRules.CheckText(Name, "name", RequestRules.MaxNameLength),
            .. RequestRules.CheckUrl(WebsiteUrl, "websiteUrl")
        ];

        if (!string.IsNullOrWhiteSpace(FeedUrl))
        {
            errors.AddRange(RequestRules.CheckUrl(FeedUrl, "feedUrl"));
        }
        else if (SourceType == NewsSourceType.Rss)
        {
            errors.Add(new ValidationResult("A feed URL is required for RSS sources.", ["feedUrl"]));
        }

        return errors;
    }
}

public sealed record CreateNewsSourceRequest : NewsSourceRequest;

public sealed record UpdateNewsSourceRequest : NewsSourceRequest
{
    [Required]
    public bool? IsActive { get; init; }
}
