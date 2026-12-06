using JrpgWatchtower.Application.DTOs;

namespace JrpgWatchtower.Application.Interfaces;

public interface IArticleWritingService
{
    Task<ArticleWritingResponse> WriteAsync(
        ArticleWritingRequest request,
        CancellationToken cancellationToken = default);
}
