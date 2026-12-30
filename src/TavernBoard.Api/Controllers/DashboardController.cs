using Microsoft.AspNetCore.Mvc;
using TavernBoard.Application.DTOs;
using TavernBoard.Application.Interfaces;

namespace TavernBoard.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(IDashboardQueryService dashboard) : ControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(CancellationToken cancellationToken) =>
        Ok(await dashboard.GetSummaryAsync(cancellationToken));
}
