using TavernBoard.Application.DTOs;

namespace TavernBoard.Application.Interfaces;

public interface IEditorialEvaluationService
{
    Task<EditorialEvaluationResponse> EvaluateAsync(
        EditorialEvaluationRequest request,
        CancellationToken cancellationToken = default);
}
