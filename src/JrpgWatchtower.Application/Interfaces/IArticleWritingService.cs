using JrpgWatchtower.Application.DTOs;

namespace JrpgWatchtower.Application.Interfaces;

public interface IArticleWritingService
{
    Task<ArticleWritingResponse> WriteAsync(
        VerifiedArticleWritingRequest request,
        CancellationToken cancellationToken = default);
}
