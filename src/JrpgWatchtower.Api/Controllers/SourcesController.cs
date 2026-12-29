using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JrpgWatchtower.Api.Controllers;

[ApiController]
[Route("api/sources")]
public class SourcesController(INewsSourceService sources) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<NewsSourceDto>>> List(CancellationToken cancellationToken) =>
        Ok(await sources.ListAsync(cancellationToken));

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<NewsSourceDto>> Create(
        CreateNewsSourceRequest request,
        CancellationToken cancellationToken)
    {
        var source = await sources.CreateAsync(request, cancellationToken);
        return Created($"/api/sources/{source.Id}", source);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NewsSourceDto>> Update(
        Guid id,
        UpdateNewsSourceRequest request,
        CancellationToken cancellationToken) =>
        await sources.UpdateAsync(id, request, cancellationToken) is { } source ? Ok(source) : NotFound();
}
