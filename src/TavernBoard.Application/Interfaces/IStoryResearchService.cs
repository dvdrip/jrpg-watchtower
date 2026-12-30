using TavernBoard.Application.DTOs;

namespace TavernBoard.Application.Interfaces;

public interface IStoryResearchService
{
    Task<StoryResearchResponse> ResearchAsync(
        StoryResearchRequest request,
        CancellationToken cancellationToken = default);
}
