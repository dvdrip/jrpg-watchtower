using TavernBoard.Application.DTOs;

namespace TavernBoard.Application.Interfaces;

public interface IArticleWritingService
{
    Task<ArticleWritingResponse> WriteAsync(
        VerifiedArticleWritingRequest request,
        CancellationToken cancellationToken = default);
}
