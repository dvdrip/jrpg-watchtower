using Microsoft.AspNetCore.Mvc;
using TavernBoard.Application.DTOs;
using TavernBoard.Application.Interfaces;

namespace TavernBoard.Api.Controllers;

[ApiController]
[Route("api/jobs")]
public class JobsController(IDashboardQueryService dashboard) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<JobDto>>> List(
        [FromQuery] JobQuery query,
        CancellationToken cancellationToken) =>
        Ok(await dashboard.ListJobsAsync(query, cancellationToken));
}
