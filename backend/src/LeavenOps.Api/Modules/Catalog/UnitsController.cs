using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Catalog;

[ApiController]
[Route("api/units")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class UnitsController(AppDbContext db) : ControllerBase
{
    // GET /api/units
    [HttpGet]
    public async Task<IEnumerable<UnitResponse>> Index()
    {
        var units = await db.Units.AsNoTracking().ToListAsync();
        return units
            .OrderBy(u => u.Dimension switch { UnitDimension.Mass => 0, UnitDimension.Volume => 1, _ => 2 })
            .ThenByDescending(u => u.FactorToBase)
            .Select(UnitResponse.From);
    }
}
