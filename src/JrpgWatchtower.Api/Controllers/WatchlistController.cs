using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JrpgWatchtower.Api.Controllers;

[ApiController]
[Route("api/watchlist")]
public class WatchlistController(IWatchlistService watchlist) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<WatchlistEntryDto>>> List(CancellationToken cancellationToken) =>
        Ok(await watchlist.ListAsync(cancellationToken));

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WatchlistEntryDto>> Create(
        CreateWatchlistEntryRequest request,
        CancellationToken cancellationToken)
    {
        var entry = await watchlist.CreateAsync(request, cancellationToken);
        return Created($"/api/watchlist/{entry.Id}", entry);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WatchlistEntryDto>> Update(
        Guid id,
        UpdateWatchlistEntryRequest request,
        CancellationToken cancellationToken) =>
        await watchlist.UpdateAsync(id, request, cancellationToken) is { } entry ? Ok(entry) : NotFound();

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        await watchlist.DeleteAsync(id, cancellationToken) ? NoContent() : NotFound();
}
