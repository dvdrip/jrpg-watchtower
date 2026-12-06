using JrpgWatchtower.Application.DTOs;

namespace JrpgWatchtower.Application.Interfaces;

public interface IStoryClassificationService
{
    Task<StoryClassificationResponse> ClassifyAsync(
        StoryClassificationRequest request,
        CancellationToken cancellationToken = default);
}
