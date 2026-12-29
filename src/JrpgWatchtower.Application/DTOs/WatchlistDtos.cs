using System.ComponentModel.DataAnnotations;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Application.DTOs;

public enum WatchlistTargetType
{
    Game,
    Franchise
}

public sealed record WatchlistEntryDto(
    Guid Id,
    WatchlistTargetType TargetType,
    string Name,
    string Description,
    WatchlistPriority Priority,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<string> ExcludedTopics);

public sealed record CreateWatchlistEntryRequest : IValidatableObject
{
    [Required]
    [EnumDataType(typeof(WatchlistTargetType))]
    public WatchlistTargetType? TargetType { get; init; }

    [Required]
    public string? Name { get; init; }

    public string? Description { get; init; }

    [Required]
    [EnumDataType(typeof(WatchlistPriority))]
    public WatchlistPriority? Priority { get; init; }

    [Required]
    public IReadOnlyList<string?>? Aliases { get; init; }

    [Required]
    public IReadOnlyList<string?>? ExcludedTopics { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
    [
        .. RequestRules.CheckText(Name, "name", RequestRules.MaxNameLength),
        .. RequestRules.CheckLength(Description, "description", RequestRules.MaxDescriptionLength),
        .. RequestRules.CheckTerms(Aliases, "aliases"),
        .. RequestRules.CheckTerms(ExcludedTopics, "excludedTopics")
    ];
}

public sealed record UpdateWatchlistEntryRequest : IValidatableObject
{
    [Required]
    [EnumDataType(typeof(WatchlistPriority))]
    public WatchlistPriority? Priority { get; init; }

    [Required]
    public bool? IsActive { get; init; }

    [Required]
    public IReadOnlyList<string?>? Aliases { get; init; }

    [Required]
    public IReadOnlyList<string?>? ExcludedTopics { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
    [
        .. RequestRules.CheckTerms(Aliases, "aliases"),
        .. RequestRules.CheckTerms(ExcludedTopics, "excludedTopics")
    ];
}
