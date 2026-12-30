using TavernBoard.Application.DTOs;

namespace TavernBoard.Application.Interfaces;

public interface IArticlePublishingService
{
    Task<PublishingResult> PublishAsync(
        PublishingRequest request,
        CancellationToken cancellationToken = default);
}
