using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Sales;

// Opening, using and closing the cash register is open to both roles (section 6).
[ApiController]
[Route("api/cash-sessions")]
[Authorize]
public class CashSessionsController(AppDbContext db, BusinessClock clock) : ControllerBase
{
    public const decimal MaxAmount = 1_000_000m;

    // GET /api/cash-sessions/current
    // 204 when no register is open.
    [HttpGet("current")]
    public async Task<ActionResult<CashSessionResponse>> Current()
    {
        var session = await db.CashSessions.AsNoTracking()
            .Include(s => s.OpenedBy)
            .SingleOrDefaultAsync(s => s.Status == CashSessionStatus.Open);
        if (session is null) return NoContent();
        return await CashSessionSummary.ToResponseAsync(db, session);
    }

    // POST /api/cash-sessions
    // The opening amount varies every day (P3), so it is always captured and never defaulted.
    [HttpPost]
    public async Task<ActionResult<CashSessionResponse>> Open(OpenCashSessionRequest request)
    {
        var amount = CashAmounts.Validate("openingAmount", request.OpeningAmount, ModelState, allowZero: true);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        if (await db.CashSessions.AnyAsync(s => s.Status == CashSessionStatus.Open))
        {
            return Conflict(new { error = "cash_session_open" });
        }

        var session = new CashSession
        {
            BusinessDate = clock.Today,
            OpenedAt = clock.UtcNow,
            OpenedById = AuthClaims.GetUserId(User)!.Value,
            OpeningAmount = amount!.Value,
        };
        db.CashSessions.Add(session);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("ix_cash_sessions_single_open"))
        {
            return Conflict(new { error = "cash_session_open" });
        }

        db.ChangeTracker.Clear();
        var saved = await db.CashSessions.AsNoTracking().Include(s => s.OpenedBy).SingleAsync(s => s.Id == session.Id);
        return Created($"/api/cash-sessions/{session.Id}", await CashSessionSummary.ToResponseAsync(db, saved));
    }
}
