using TavernBoard.Application.DTOs;

namespace TavernBoard.Application.Interfaces;

public interface IStoryClassificationService
{
    Task<StoryClassificationResponse> ClassifyAsync(
        StoryClassificationRequest request,
        CancellationToken cancellationToken = default);
}
