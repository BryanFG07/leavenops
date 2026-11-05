using Microsoft.AspNetCore.Mvc;

namespace LeavenOps.Api.Modules.Business;

public record BusinessResponse(string Name, string TimeZone, string Currency);

// Public settings of this installation. The system is generic; the business it runs for
// (name shown on the login page and header) is configuration, never code.
[ApiController]
[Route("api/business")]
public class BusinessController(IConfiguration config) : ControllerBase
{
    public const string DefaultName = "LeavenOps";

    // GET /api/business
    [HttpGet]
    public BusinessResponse Get()
    {
        var name = config["Business:Name"];
        return new BusinessResponse(
            string.IsNullOrWhiteSpace(name) ? DefaultName : name.Trim(),
            config["Business:TimeZone"] ?? "America/Monterrey",
            config["Business:Currency"] ?? "MXN");
    }
}
