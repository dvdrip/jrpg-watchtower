using Microsoft.AspNetCore.Mvc;
using TavernBoard.Application.DTOs;
using TavernBoard.Application.Interfaces;

namespace TavernBoard.Api.Controllers;

[ApiController]
[Route("api/upcoming-games")]
public class UpcomingGamesController(IUpcomingGamesService games) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UpcomingGameDto>>> List(CancellationToken cancellationToken) =>
        Ok(await games.ListAsync(cancellationToken));

    [HttpPut("{id:guid}/hidden")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetHidden(
        Guid id,
        HideUpcomingGameRequest request,
        CancellationToken cancellationToken) =>
        await games.SetHiddenAsync(id, request.IsHidden!.Value, cancellationToken) ? NoContent() : NotFound();
}
