using Microsoft.AspNetCore.Mvc;
using TavernBoard.Application.DTOs;
using TavernBoard.Application.Interfaces;

namespace TavernBoard.Api.Controllers;

[ApiController]
[Route("api/news")]
public class NewsController(IDashboardQueryService dashboard) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<NewsListItemDto>>> List(
        [FromQuery] NewsQuery query,
        CancellationToken cancellationToken) =>
        Ok(await dashboard.ListNewsAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NewsDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        await dashboard.GetNewsItemAsync(id, cancellationToken) is { } item ? Ok(item) : NotFound();
}
