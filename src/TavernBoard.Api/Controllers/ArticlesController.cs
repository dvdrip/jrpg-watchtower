using Microsoft.AspNetCore.Mvc;
using TavernBoard.Application.DTOs;
using TavernBoard.Application.Interfaces;

namespace TavernBoard.Api.Controllers;

[ApiController]
[Route("api/articles")]
public class ArticlesController(IDashboardQueryService dashboard) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ArticleListItemDto>>> List(
        [FromQuery] ArticleQuery query,
        CancellationToken cancellationToken) =>
        Ok(await dashboard.ListArticlesAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ArticleDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        await dashboard.GetArticleAsync(id, cancellationToken) is { } article ? Ok(article) : NotFound();
}
