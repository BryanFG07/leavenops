using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LeavenOps.Api.Modules.Expenses;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Sales;

// Opening, using and closing the cash register is open to both roles; the history is admin-only (section 6).
[ApiController]
[Route("api/cash-sessions")]
[Authorize]
public class CashSessionsController(AppDbContext db, BusinessClock clock) : ControllerBase
{
    public const decimal MaxAmount = 1_000_000m;
    public const int MaxHistoryDays = 366;

    // GET /api/cash-sessions/current
    // 204 when no register is open.
    [HttpGet("current")]
    public async Task<ActionResult<CashSessionResponse>> Current()
    {
        var session = await Sessions().SingleOrDefaultAsync(s => s.Status == CashSessionStatus.Open);
        if (session is null) return NoContent();
        return await CashSessionSummary.ToResponseAsync(db, session, hideOpenCash: !IsAdmin);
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
            OpenedById = UserId,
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
        return Created($"/api/cash-sessions/{session.Id}", await CashSessionSummary.ToResponseAsync(db, await Sessions().SingleAsync(s => s.Id == session.Id), hideOpenCash: !IsAdmin));
    }

    // GET /api/cash-sessions/{id}/movements
    // The cashier only reads the movements of the open register.
    [HttpGet("{id:guid}/movements")]
    public async Task<ActionResult<IEnumerable<CashMovementResponse>>> Movements(Guid id)
    {
        var session = await db.CashSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id);
        if (session is null || (!IsAdmin && session.Status != CashSessionStatus.Open)) return NotFound();
        return await LoadMovementsAsync(id);
    }

    // POST /api/cash-sessions/{id}/movements
    // A withdrawal or a deposit of cash, with a reason. Only while the register is open.
    [HttpPost("{id:guid}/movements")]
    public async Task<ActionResult<CashMovementResponse>> AddMovement(Guid id, CashMovementRequest request)
    {
        if (!CashMovementType.IsValid(request.Type)) ModelState.AddModelError("type", "invalid_type");
        var amount = CashAmounts.Validate("amount", request.Amount, ModelState);
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length == 0) ModelState.AddModelError("reason", "required");
        else if (reason.Length > CashMovement.ReasonMaxLength) ModelState.AddModelError("reason", "too_long");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var session = await LockAsync(id);
        if (session is null) return NotFound();
        if (session.Status != CashSessionStatus.Open) return Conflict(new { error = "cash_session_closed" });

        var movement = new CashMovement
        {
            CashSessionId = id,
            Type = request.Type!,
            Amount = amount!.Value,
            Reason = reason,
            CreatedById = UserId,
            CreatedAt = clock.UtcNow,
        };
        db.CashMovements.Add(movement);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        var saved = (await LoadMovementsAsync(id)).Single(m => m.Id == movement.Id);
        return Created($"/api/cash-sessions/{id}/movements", saved);
    }

    // POST /api/cash-sessions/{id}/close
    // Blind count (P6): the counted cash is captured first; expected cash and the difference are
    // only revealed in the answer. The figures are frozen and never recalculated.
    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<CashSessionResponse>> Close(Guid id, CloseCashSessionRequest request)
    {
        var counted = CashAmounts.Validate("countedCash", request.CountedCash, ModelState, allowZero: true);
        var notes = CleanNotes(request.Notes);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var session = await LockAsync(id);
        if (session is null) return NotFound();
        if (session.Status != CashSessionStatus.Open) return Conflict(new { error = "cash_session_closed" });

        var totals = await CashSessionSummary.LoadTotalsAsync(db, id);
        var expected = totals.ExpectedCash(session.OpeningAmount);
        session.Status = CashSessionStatus.Closed;
        session.ClosedAt = clock.UtcNow;
        session.ClosedById = UserId;
        session.ExpectedCash = expected;
        session.CountedCash = counted;
        session.Difference = counted - expected;
        session.Notes = notes;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        db.ChangeTracker.Clear();
        return await CashSessionSummary.ToResponseAsync(db, await Sessions().SingleAsync(s => s.Id == id));
    }

    // PATCH /api/cash-sessions/{id}/notes
    // Explains a difference after the blind count. The cashier can only annotate the register they
    // closed today; the counted figures never change.
    [HttpPatch("{id:guid}/notes")]
    public async Task<ActionResult<CashSessionResponse>> UpdateNotes(Guid id, CashSessionNotesRequest request)
    {
        var notes = CleanNotes(request.Notes);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var session = await db.CashSessions.SingleOrDefaultAsync(s => s.Id == id);
        if (session is null) return NotFound();
        if (session.Status != CashSessionStatus.Closed) return Conflict(new { error = "cash_session_open" });
        if (!IsAdmin && (session.ClosedById != UserId || session.BusinessDate != clock.Today)) return Forbid();

        session.Notes = notes;
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        return await CashSessionSummary.ToResponseAsync(db, await Sessions().SingleAsync(s => s.Id == id));
    }

    // GET /api/cash-sessions?from=&to=
    // Close-out history by business date, newest first. Defaults to the last 30 days.
    [HttpGet]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<IEnumerable<CashSessionResponse>>> Index(DateOnly? from, DateOnly? to)
    {
        var end = to ?? clock.Today;
        var start = from ?? end.AddDays(-29);
        if (start > end) ModelState.AddModelError("from", "invalid_range");
        else if (end.DayNumber - start.DayNumber >= MaxHistoryDays) ModelState.AddModelError("from", "range_too_long");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var sessions = await Sessions()
            .Where(s => s.BusinessDate >= start && s.BusinessDate <= end)
            .OrderByDescending(s => s.Number)
            .ToListAsync();
        var result = new List<CashSessionResponse>();
        foreach (var session in sessions) result.Add(await CashSessionSummary.ToResponseAsync(db, session));
        return result;
    }

    // GET /api/cash-sessions/{id}
    [HttpGet("{id:guid}")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<CashSessionDetailResponse>> Show(Guid id)
    {
        var session = await Sessions().SingleOrDefaultAsync(s => s.Id == id);
        if (session is null) return NotFound();

        var late = new List<LateCancellationResponse>();
        if (session.ClosedAt is { } closedAt)
        {
            var rows = await db.Sales.AsNoTracking()
                .Where(s => s.CashSessionId == id && s.Status == SaleStatus.Cancelled && s.CancelledAt > closedAt)
                .OrderBy(s => s.CancelledAt)
                .Select(s => new
                {
                    s.Id, s.Number, s.Total, CancelledAt = s.CancelledAt!.Value, CancelledByName = s.CancelledBy!.Name, s.CancelReason,
                    Cash = s.Payments.Where(p => p.Method == SalePaymentMethod.Cash).Sum(p => (decimal?)p.Amount) ?? 0m,
                })
                .ToListAsync();
            late = rows.Select(r => new LateCancellationResponse(r.Id, Sale.FormatFolio(r.Number), r.Total, r.Cash,
                r.CancelledAt, r.CancelledByName, r.CancelReason!)).ToList();
        }

        return new CashSessionDetailResponse(await CashSessionSummary.ToResponseAsync(db, session), await LoadMovementsAsync(id), late);
    }

    private bool IsAdmin => User.IsInRole(UserRole.Admin);

    private Guid UserId => AuthClaims.GetUserId(User)!.Value;

    private IQueryable<CashSession> Sessions() =>
        db.CashSessions.AsNoTracking().Include(s => s.OpenedBy).Include(s => s.ClosedBy);

    private Task<CashSession?> LockAsync(Guid id) =>
        db.CashSessions.FromSql($"SELECT * FROM cash_sessions WHERE id = {id} FOR UPDATE").SingleOrDefaultAsync();

    private async Task<List<CashMovementResponse>> LoadMovementsAsync(Guid sessionId)
    {
        var rows = await db.CashMovements.AsNoTracking()
            .Where(m => m.CashSessionId == sessionId)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new CashMovementResponse(m.Id, m.Type, m.Amount, m.Reason, m.CreatedAt, m.CreatedBy.Name, null))
            .ToListAsync();
        if (!IsAdmin) return rows;

        var ids = rows.Select(r => r.Id).ToList();
        var links = await db.Expenses.AsNoTracking()
            .Where(e => e.Status == ExpenseStatus.Confirmed)
            .SelectMany(e => e.Payments.Where(p => p.CashMovementId != null && ids.Contains(p.CashMovementId.Value))
                .Select(p => new { MovementId = p.CashMovementId!.Value, ExpenseId = e.Id }))
            .ToListAsync();
        var byMovement = links.GroupBy(l => l.MovementId).ToDictionary(g => g.Key, g => g.First().ExpenseId);
        return rows.Select(r => byMovement.TryGetValue(r.Id, out var expenseId) ? r with { ExpenseId = expenseId } : r).ToList();
    }

    private string? CleanNotes(string? notes)
    {
        var clean = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (clean?.Length > CashSession.NotesMaxLength) ModelState.AddModelError("notes", "too_long");
        return clean;
    }
}
