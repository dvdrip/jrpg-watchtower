using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JrpgWatchtower.Api.Controllers;

[ApiController]
[Route("api/upcoming-games")]
public class UpcomingGamesController(IUpcomingGamesService games) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UpcomingGameDto>>> List(CancellationToken cancellationToken) =>
        Ok(await games.ListAsync(cancellationToken));
}
