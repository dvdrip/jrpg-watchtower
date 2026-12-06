using JrpgWatchtower.Application.DTOs;

namespace JrpgWatchtower.Application.Interfaces;

public interface IEditorialEvaluationService
{
    Task<EditorialEvaluationResponse> EvaluateAsync(
        EditorialEvaluationRequest request,
        CancellationToken cancellationToken = default);
}
