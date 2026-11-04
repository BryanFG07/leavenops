using Microsoft.AspNetCore.Mvc;

namespace LeavenOps.Api.Modules.Health;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    // GET /api/health
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok" });
}
