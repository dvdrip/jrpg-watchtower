using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JrpgWatchtower.Api.Controllers;

[ApiController]
[Route("api/released-games")]
public class ReleasedGamesController(IReleasedGamesService games) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ReleasedGameDto>>> List(CancellationToken cancellationToken) =>
        Ok(await games.ListAsync(cancellationToken));
}
