using Microsoft.AspNetCore.Mvc;
using TavernBoard.Application.DTOs;
using TavernBoard.Application.Interfaces;

namespace TavernBoard.Api.Controllers;

[ApiController]
[Route("api/publications")]
public class PublicationsController(IDashboardQueryService dashboard) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<PublicationDto>>> List(
        [FromQuery] PublicationQuery query,
        CancellationToken cancellationToken) =>
        Ok(await dashboard.ListPublicationsAsync(query, cancellationToken));
}
