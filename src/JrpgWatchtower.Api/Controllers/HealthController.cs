using Microsoft.AspNetCore.Mvc;

namespace JrpgWatchtower.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Get() => Ok(new { status = "healthy", service = "JrpgWatchtower.Api" });
}
