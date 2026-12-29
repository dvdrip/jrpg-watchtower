using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JrpgWatchtower.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(IDashboardQueryService dashboard) : ControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(CancellationToken cancellationToken) =>
        Ok(await dashboard.GetSummaryAsync(cancellationToken));
}
