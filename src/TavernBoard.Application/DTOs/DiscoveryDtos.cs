namespace TavernBoard.Application.DTOs;

public sealed record DiscoveredNewsDto(
    string Title,
    string? Description,
    string SourceUrl,
    DateTimeOffset? PublishedAt);
