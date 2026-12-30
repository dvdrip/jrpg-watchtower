using Microsoft.AspNetCore.Mvc;
using TavernBoard.Application.DTOs;
using TavernBoard.Application.Interfaces;

namespace TavernBoard.Api.Controllers;

[ApiController]
[Route("api/released-games")]
public class ReleasedGamesController(IReleasedGamesService games) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ReleasedGameDto>>> List(CancellationToken cancellationToken) =>
        Ok(await games.ListAsync(cancellationToken));
}
