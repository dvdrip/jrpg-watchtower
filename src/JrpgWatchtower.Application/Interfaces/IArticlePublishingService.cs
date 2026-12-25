using JrpgWatchtower.Application.DTOs;

namespace JrpgWatchtower.Application.Interfaces;

public interface IArticlePublishingService
{
    Task<PublishingResult> PublishAsync(
        PublishingRequest request,
        CancellationToken cancellationToken = default);
}
