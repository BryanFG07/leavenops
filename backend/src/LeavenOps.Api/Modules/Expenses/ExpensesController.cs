using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Sales;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Expenses;

// Expenses are admin-only (P1). Section 5 of docs/e4-expenses.md.
[ApiController]
[Route("api/expenses")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class ExpensesController(AppDbContext db, BusinessClock clock) : ControllerBase
{
    public const int MaxAgeDays = 365;
    public const int WorkDaysPerWeek = 6;

    // POST /api/expenses
    // Idempotent. Without a payment the expense is recorded as pending.
    [HttpPost]
    public async Task<ActionResult<ExpenseResponse>> Store(RecordExpenseRequest request)
    {
        if (request.IdempotencyKey is null || request.IdempotencyKey == Guid.Empty)
        {
            ModelState.AddModelError("idempotencyKey", "required");
            return ValidationProblem(ModelState);
        }
        if (await Full().SingleOrDefaultAsync(e => e.IdempotencyKey == request.IdempotencyKey) is { } existing)
        {
            return Ok(ExpenseResponse.From(existing));
        }

        var today = clock.Today;
        var incurredOn = request.IncurredOn ?? today;
        if (incurredOn > today) ModelState.AddModelError("incurredOn", "future_date");
        else if (incurredOn < today.AddDays(-MaxAgeDays)) ModelState.AddModelError("incurredOn", "too_old");

        var category = request.CategoryId is null ? null : await db.ExpenseCategories.SingleOrDefaultAsync(c => c.Id == request.CategoryId);
        if (category is null) ModelState.AddModelError("categoryId", request.CategoryId is null ? "required" : "not_found");
        else if (!category.IsActive) ModelState.AddModelError("categoryId", "inactive");

        var description = CleanDescription(request.Description);
        var amount = ValidateAmount(request.Amount);
        var notes = CleanNotes(request.Notes);
        var kind = request.Kind ?? ExpenseKind.Regular;
        if (!ExpenseKind.IsValid(kind)) ModelState.AddModelError("kind", "invalid_type");
        // Wages (and rest days) always name the person paid.
        var person = await FindPersonAsync(request.PersonId, required: kind == ExpenseKind.RestDay || category?.IsWages == true);
        // One rest day per person and week.
        if (kind == ExpenseKind.RestDay && person is not null)
        {
            var weekStart = WeekStartOf(incurredOn);
            var weekEnd = weekStart.AddDays(6);
            if (await db.Expenses.AnyAsync(e => e.PersonId == person.Id && e.Kind == ExpenseKind.RestDay
                && e.Status == ExpenseStatus.Confirmed && e.IncurredOn >= weekStart && e.IncurredOn <= weekEnd))
            {
                ModelState.AddModelError("kind", "rest_day_exists");
            }
        }
        if (request.SupplierId is not null && !await db.Suppliers.AnyAsync(s => s.Id == request.SupplierId))
        {
            ModelState.AddModelError("supplierId", "not_found");
        }
        RecurringExpense? recurring = null;
        if (request.RecurringExpenseId is not null)
        {
            recurring = await db.RecurringExpenses.SingleOrDefaultAsync(r => r.Id == request.RecurringExpenseId);
            if (recurring is null) ModelState.AddModelError("recurringExpenseId", "not_found");
        }

        var payment = request.Payment is null ? null : ExpensePayments.Validate(request.Payment, "payment.", incurredOn, today, ModelState);
        if (payment?.Amount > amount) ModelState.AddModelError("payment.amount", "exceeds_balance");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var expense = new Expense
        {
            IncurredOn = incurredOn,
            CategoryId = category!.Id,
            Description = description,
            Amount = amount!.Value,
            PersonId = person?.Id,
            Payee = person?.Name,
            SupplierId = request.SupplierId,
            Kind = kind,
            Notes = notes,
            RecurringExpenseId = recurring?.Id,
            Period = recurring is null ? null : RecurringFrequency.PeriodOf(recurring.Frequency, incurredOn),
            IdempotencyKey = request.IdempotencyKey.Value,
            CreatedById = UserId,
            CreatedAt = clock.UtcNow,
        };

        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            CashSession? session = null;
            if (payment?.FromCashRegister == true)
            {
                (session, var error) = await ExpensePayments.LockOpenRegisterAsync(db, today);
                if (error is not null) return Conflict(new { error });
            }

            db.Expenses.Add(expense);
            await db.SaveChangesAsync();

            if (payment is not null)
            {
                var paid = payment.Amount ?? expense.Amount;
                var movement = session is null ? null : ExpensePayments.AddMovement(db, session.Id, CashMovementType.Withdrawal, paid,
                    $"Gasto {expense.Folio}: {expense.Description}", UserId, clock.UtcNow);
                ExpensePayments.Pay(expense, paid, payment, movement?.Id, null, UserId, clock.UtcNow);
                await db.SaveChangesAsync();
            }
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("ix_expenses_idempotency_key"))
        {
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            return Ok(ExpenseResponse.From((await Full().SingleAsync(e => e.IdempotencyKey == request.IdempotencyKey))));
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("ix_expenses_recurring_period"))
        {
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            if (await Full().SingleOrDefaultAsync(e => e.IdempotencyKey == request.IdempotencyKey) is { } replay)
            {
                return Ok(ExpenseResponse.From(replay));
            }
            return Conflict(new { error = "already_recorded_this_month" });
        }

        db.ChangeTracker.Clear();
        return Created($"/api/expenses/{expense.Id}", ExpenseResponse.From((await LoadAsync(expense.Id))!));
    }

    // GET /api/expenses?from=&to=&categoryId=&status=&paymentStatus=&personId=
    // Defaults to the current month.
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ExpenseSummaryResponse>>> Index(
        DateOnly? from, DateOnly? to, Guid? categoryId, string? status, string? paymentStatus, Guid? personId)
    {
        var today = clock.Today;
        var start = from ?? new DateOnly(today.Year, today.Month, 1);
        var end = to ?? start.AddMonths(1).AddDays(-1);
        if (start > end) ModelState.AddModelError("from", "invalid_range");
        else if (end.DayNumber - start.DayNumber >= CashSessionsController.MaxHistoryDays) ModelState.AddModelError("from", "range_too_long");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var query = db.Expenses.AsNoTracking().Where(e => e.IncurredOn >= start && e.IncurredOn <= end);
        if (categoryId is not null) query = query.Where(e => e.CategoryId == categoryId);
        if (status is not null) query = query.Where(e => e.Status == status);
        if (paymentStatus is not null) query = query.Where(e => e.PaymentStatus == paymentStatus);
        if (personId is not null) query = query.Where(e => e.PersonId == personId);

        var rows = await query.OrderByDescending(e => e.IncurredOn).ThenByDescending(e => e.Number)
            .Select(e => new
            {
                e.Id, e.Number, e.IncurredOn, CategoryName = e.Category.Name, CategoryType = e.Category.Type, e.Description,
                e.PersonId, e.Payee, e.Amount, e.PaidAmount, e.PaymentStatus, e.Kind, e.Status,
            })
            .ToListAsync();
        return rows.Select(e => new ExpenseSummaryResponse(e.Id, Expense.FormatFolio(e.Number), e.IncurredOn, e.CategoryName,
            e.CategoryType, e.Description, e.PersonId, e.Payee, e.Amount, e.Amount - e.PaidAmount, e.PaymentStatus, e.Kind, e.Status)).ToList();
    }

    // GET /api/expenses/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ExpenseResponse>> Show(Guid id)
    {
        var expense = await LoadAsync(id);
        return expense is null ? NotFound() : ExpenseResponse.From(expense);
    }

    // PATCH /api/expenses/{id}
    // Corrects description, payee and notes only; amounts never change.
    [HttpPatch("{id:guid}")]
    public async Task<ActionResult<ExpenseResponse>> Update(Guid id, UpdateExpenseRequest request)
    {
        var expense = await db.Expenses.SingleOrDefaultAsync(e => e.Id == id);
        if (expense is null) return NotFound();

        if (request.Description is not null) expense.Description = CleanDescription(request.Description);
        if (request.ClearPerson)
        {
            if (expense.CategoryId == ExpenseCategory.WagesId) ModelState.AddModelError("personId", "required");
            expense.PersonId = null;
            expense.Payee = null;
        }
        else if (request.PersonId is not null && request.PersonId != expense.PersonId)
        {
            var person = await FindPersonAsync(request.PersonId, required: true);
            if (person is not null)
            {
                expense.PersonId = person.Id;
                expense.Payee = person.Name;
            }
        }
        if (request.Notes is not null) expense.Notes = CleanNotes(request.Notes);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return ExpenseResponse.From((await LoadAsync(id))!);
    }

    // POST /api/expenses/{id}/payments
    // A full or partial payment (an advance). Idempotent through its key.
    [HttpPost("{id:guid}/payments")]
    public async Task<ActionResult<ExpenseResponse>> AddPayment(Guid id, ExpensePaymentRequest request)
    {
        if (request.IdempotencyKey is null || request.IdempotencyKey == Guid.Empty)
        {
            ModelState.AddModelError("idempotencyKey", "required");
            return ValidationProblem(ModelState);
        }
        if (await db.ExpensePayments.AnyAsync(p => p.PaymentGroupId == request.IdempotencyKey))
        {
            var replay = await LoadAsync(id);
            return replay is null ? NotFound() : ExpenseResponse.From(replay);
        }

        var today = clock.Today;
        await using var transaction = await db.Database.BeginTransactionAsync();
        var expense = await db.Expenses.FromSql($"SELECT * FROM expenses WHERE id = {id} FOR UPDATE").SingleOrDefaultAsync();
        if (expense is null) return NotFound();
        if (expense.Status == ExpenseStatus.Cancelled) return Conflict(new { error = "expense_cancelled" });
        // A concurrent request with the same key may have paid while this one waited for the lock.
        if (await db.ExpensePayments.AnyAsync(p => p.PaymentGroupId == request.IdempotencyKey))
        {
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            return ExpenseResponse.From((await LoadAsync(id))!);
        }
        if (expense.Balance == 0) return Conflict(new { error = "already_paid" });

        var payment = ExpensePayments.Validate(request, "", expense.IncurredOn, today, ModelState);
        if (payment?.Amount > expense.Balance) ModelState.AddModelError("amount", "exceeds_balance");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var amount = payment!.Amount ?? expense.Balance;
        CashMovement? movement = null;
        if (payment.FromCashRegister)
        {
            var (session, error) = await ExpensePayments.LockOpenRegisterAsync(db, today);
            if (error is not null) return Conflict(new { error });
            movement = ExpensePayments.AddMovement(db, session!.Id, CashMovementType.Withdrawal, amount,
                $"Pago gasto {expense.Folio}: {expense.Description}", UserId, clock.UtcNow);
        }
        ExpensePayments.Pay(expense, amount, payment, movement?.Id, request.IdempotencyKey, UserId, clock.UtcNow);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        db.ChangeTracker.Clear();
        return ExpenseResponse.From((await LoadAsync(id))!);
    }

    // GET /api/expenses/balances
    // Unpaid wages per payee ("Le debes $X"); only wages have a payee balance.
    [HttpGet("balances")]
    public async Task<IEnumerable<PayeeBalanceResponse>> Balances()
    {
        var rows = await Owed().AsNoTracking()
            .Select(e => new { PersonId = e.PersonId!.Value, Name = e.Person!.Name, e.Amount, e.PaidAmount, e.IncurredOn })
            .ToListAsync();
        return rows.GroupBy(r => r.PersonId)
            .Select(g => new PayeeBalanceResponse(
                g.Key,
                g.First().Name,
                g.Sum(r => r.Amount - r.PaidAmount),
                g.Count(),
                g.Min(r => r.IncurredOn)))
            .OrderBy(b => b.Payee)
            .ToList();
    }

    // GET /api/expenses/weeks?personId=
    // The weeks (Monday to Sunday) with unpaid wages and no rest day yet, each with its suggested rest
    // day: daily pay × days worked ÷ 6. The daily pay is the person's usual one, or else their latest
    // wage that week. Payments do not change it: every worked day counts, paid or not.
    [HttpGet("weeks")]
    public async Task<ActionResult<PayeeWeeksResponse>> Weeks(Guid? personId)
    {
        var person = await FindPersonAsync(personId, required: true, mustBeActive: false);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var key = person!.Id;
        var today = clock.Today;

        var owed = await Owed().Where(e => e.PersonId == key).SumAsync(e => (decimal?)(e.Amount - e.PaidAmount)) ?? 0m;
        var pendingDays = await Owed().Where(e => e.PersonId == key && e.Kind == ExpenseKind.Regular)
            .Select(e => e.IncurredOn).Distinct().ToListAsync();
        var starts = pendingDays.Select(WeekStartOf).Distinct().Order().ToList();
        var weeks = new List<RestDayWeekResponse>();
        if (starts.Count > 0)
        {
            var from = starts[0];
            var to = starts[^1].AddDays(6);
            var rows = await db.Expenses.AsNoTracking()
                .Where(e => e.PersonId == key && e.CategoryId == ExpenseCategory.WagesId && e.Status == ExpenseStatus.Confirmed
                    && e.IncurredOn >= from && e.IncurredOn <= to)
                .Select(e => new { e.Kind, e.IncurredOn, e.Amount, e.Number })
                .ToListAsync();
            foreach (var start in starts)
            {
                var weekEnd = start.AddDays(6);
                var week = rows.Where(e => e.IncurredOn >= start && e.IncurredOn <= weekEnd).ToList();
                if (week.Any(e => e.Kind == ExpenseKind.RestDay)) continue;
                var worked = week.Where(e => e.Kind == ExpenseKind.Regular).ToList();
                var daysWorked = worked.Select(e => e.IncurredOn).Distinct().Count();
                decimal? dailyRate = person.DailyRate
                    ?? worked.OrderByDescending(e => e.IncurredOn).ThenByDescending(e => e.Number).First().Amount;
                var suggested = Math.Round(dailyRate.Value * daysWorked / WorkDaysPerWeek, 2, MidpointRounding.AwayFromZero);
                weeks.Add(new RestDayWeekResponse(start, weekEnd, daysWorked, dailyRate, suggested, today < weekEnd));
            }
        }
        return new PayeeWeeksResponse(person.Id, person.Name, owed, weeks);
    }

    // Monday of the date's week.
    public static DateOnly WeekStartOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    // POST /api/expenses/pay-balance
    // Pays the unpaid wages of a payee, oldest first, with one register withdrawal ("Pagar semana").
    [HttpPost("pay-balance")]
    public async Task<ActionResult<PayBalanceResponse>> PayBalance(PayBalanceRequest request)
    {
        var person = await FindPersonAsync(request.PersonId, required: true, mustBeActive: false);
        if (request.IdempotencyKey is null || request.IdempotencyKey == Guid.Empty) ModelState.AddModelError("idempotencyKey", "required");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var key = person!.Id;
        var payee = person.Name;
        if (await db.ExpensePayments.AnyAsync(p => p.PaymentGroupId == request.IdempotencyKey))
        {
            return await BalanceResultAsync(key, payee, request.IdempotencyKey!.Value);
        }

        var today = clock.Today;
        await using var transaction = await db.Database.BeginTransactionAsync();
        var pending = await db.Expenses
            .FromSql($"""
                SELECT * FROM expenses
                WHERE person_id = {key} AND category_id = {ExpenseCategory.WagesId} AND status = 'confirmed' AND paid_amount < amount
                ORDER BY incurred_on, number
                FOR UPDATE
                """)
            .ToListAsync();
        if (await db.ExpensePayments.AnyAsync(p => p.PaymentGroupId == request.IdempotencyKey))
        {
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            return await BalanceResultAsync(key, payee, request.IdempotencyKey!.Value);
        }
        var owed = pending.Sum(e => e.Balance);
        if (owed == 0) return Conflict(new { error = "nothing_owed" });

        var payment = ExpensePayments.Validate(
            new ExpensePaymentRequest(request.IdempotencyKey, request.Amount, request.PaidOn, request.Method, request.FromCashRegister),
            "", pending.Max(e => e.IncurredOn), today, ModelState);
        if (payment?.Amount > owed) ModelState.AddModelError("amount", "exceeds_balance");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var total = payment!.Amount ?? owed;
        CashMovement? movement = null;
        if (payment.FromCashRegister)
        {
            var (session, error) = await ExpensePayments.LockOpenRegisterAsync(db, today);
            if (error is not null) return Conflict(new { error });
            movement = ExpensePayments.AddMovement(db, session!.Id, CashMovementType.Withdrawal, total, $"Pago a {payee}", UserId, clock.UtcNow);
        }

        var left = total;
        foreach (var expense in pending.OrderBy(e => e.IncurredOn).ThenBy(e => e.Number))
        {
            if (left == 0) break;
            var part = Math.Min(left, expense.Balance);
            ExpensePayments.Pay(expense, part, payment, movement?.Id, request.IdempotencyKey, UserId, clock.UtcNow);
            left -= part;
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        db.ChangeTracker.Clear();
        return await BalanceResultAsync(key, payee, request.IdempotencyKey!.Value);
    }

    // POST /api/expenses/{id}/cancel
    // Cash that left the register for this expense goes back with a deposit while that register is
    // open. A closed register is never recalculated. A converted withdrawal is left as it was: that
    // money did leave the register.
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<ExpenseResponse>> Cancel(Guid id, CancelExpenseRequest request)
    {
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length == 0) ModelState.AddModelError("reason", "required");
        else if (reason.Length > Expense.ReasonMaxLength) ModelState.AddModelError("reason", "too_long");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var expense = await db.Expenses.FromSql($"SELECT * FROM expenses WHERE id = {id} FOR UPDATE")
            .Include(e => e.Payments).SingleOrDefaultAsync();
        if (expense is null) return NotFound();
        if (expense.Status == ExpenseStatus.Cancelled) return Conflict(new { error = "already_cancelled" });

        expense.Status = ExpenseStatus.Cancelled;
        expense.CancelledAt = clock.UtcNow;
        expense.CancelledById = UserId;
        expense.CancelReason = reason;

        var fromRegister = expense.Payments
            .Where(p => p.CashMovementId is not null && p.CashMovementId != expense.SourceCashMovementId)
            .GroupBy(p => p.CashMovementId!.Value)
            .Select(g => new { MovementId = g.Key, Amount = g.Sum(p => p.Amount) })
            .ToList();
        foreach (var refund in fromRegister)
        {
            var sessionId = await db.CashMovements.Where(m => m.Id == refund.MovementId).Select(m => m.CashSessionId).SingleAsync();
            var session = await db.CashSessions.FromSql($"SELECT * FROM cash_sessions WHERE id = {sessionId} FOR UPDATE").SingleAsync();
            // A closed register is never recalculated, and an outdated one only waits for its close-out.
            if (session.Status != CashSessionStatus.Open || session.BusinessDate != clock.Today) continue;
            ExpensePayments.AddMovement(db, session.Id, CashMovementType.Deposit, refund.Amount,
                $"Cancelación gasto {expense.Folio}", UserId, clock.UtcNow);
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        db.ChangeTracker.Clear();
        return ExpenseResponse.From((await LoadAsync(id))!);
    }

    // POST /api/cash-movements/{id}/expense
    // "Convertir en gasto": records a cashier's withdrawal as a paid cash expense, linked to it, without
    // another register movement. A withdrawal becomes at most one confirmed expense.
    [HttpPost("/api/cash-movements/{id:guid}/expense")]
    public async Task<ActionResult<ExpenseResponse>> ConvertMovement(Guid id, ConvertCashMovementRequest request)
    {
        var movement = await db.CashMovements.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id);
        if (movement is null) return NotFound();
        if (movement.Type != CashMovementType.Withdrawal) return Conflict(new { error = "not_a_withdrawal" });
        // A withdrawal made by an expense payment belongs to that expense even if it was cancelled
        // (its cash may already have been returned with a deposit).
        var alreadyExpense = await db.ExpensePayments.AnyAsync(p => p.CashMovementId == id
                && db.Expenses.Any(e => e.Id == p.ExpenseId && (e.Status == ExpenseStatus.Confirmed || e.SourceCashMovementId != id)));
        if (alreadyExpense) return Conflict(new { error = "already_expense" });

        var category = request.CategoryId is null ? null : await db.ExpenseCategories.SingleOrDefaultAsync(c => c.Id == request.CategoryId);
        if (category is null) ModelState.AddModelError("categoryId", request.CategoryId is null ? "required" : "not_found");
        else if (!category.IsActive) ModelState.AddModelError("categoryId", "inactive");
        var description = CleanDescription(string.IsNullOrWhiteSpace(request.Description) ? movement.Reason : request.Description);
        var person = await FindPersonAsync(request.PersonId, required: category?.IsWages == true);
        var notes = CleanNotes(request.Notes);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var day = await db.CashSessions.Where(s => s.Id == movement.CashSessionId).Select(s => s.BusinessDate).SingleAsync();
        var expense = new Expense
        {
            IncurredOn = day,
            CategoryId = category!.Id,
            Description = description,
            Amount = movement.Amount,
            PersonId = person?.Id,
            Payee = person?.Name,
            Notes = notes,
            SourceCashMovementId = id,
            IdempotencyKey = Guid.CreateVersion7(),
            CreatedById = UserId,
            CreatedAt = clock.UtcNow,
        };
        ExpensePayments.Pay(expense, movement.Amount,
            new ExpensePayments.Validated(movement.Amount, day, ExpensePaymentMethod.Cash, true), id, null, UserId, clock.UtcNow);
        db.Expenses.Add(expense);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("ix_expenses_source_cash_movement"))
        {
            return Conflict(new { error = "already_expense" });
        }

        db.ChangeTracker.Clear();
        return Created($"/api/expenses/{expense.Id}", ExpenseResponse.From((await LoadAsync(expense.Id))!));
    }

    private Guid UserId => AuthClaims.GetUserId(User)!.Value;

    // Unpaid wages with a payee: what "Le debes $X" and "Pagar semana" work on. Other pending
    // expenses are paid one by one with POST /api/expenses/{id}/payments.
    private IQueryable<Expense> Owed() =>
        db.Expenses.Where(e => e.PersonId != null && e.CategoryId == ExpenseCategory.WagesId
            && e.Status == ExpenseStatus.Confirmed && e.PaidAmount < e.Amount);

    private async Task<PayBalanceResponse> BalanceResultAsync(Guid personId, string payee, Guid groupId)
    {
        var paid = await db.ExpensePayments.Where(p => p.PaymentGroupId == groupId).SumAsync(p => p.Amount);
        var owed = await Owed().Where(e => e.PersonId == personId).SumAsync(e => (decimal?)(e.Amount - e.PaidAmount)) ?? 0m;
        var ids = await db.ExpensePayments.Where(p => p.PaymentGroupId == groupId).Select(p => p.ExpenseId).ToListAsync();
        var expenses = await db.Expenses.AsNoTracking().Where(e => ids.Contains(e.Id)).Include(e => e.Category)
            .OrderBy(e => e.IncurredOn).ThenBy(e => e.Number).ToListAsync();
        return new PayBalanceResponse(personId, payee, paid, owed, expenses.Select(e => new ExpenseSummaryResponse(e.Id, e.Folio, e.IncurredOn,
            e.Category.Name, e.Category.Type, e.Description, e.PersonId, e.Payee, e.Amount, e.Balance, e.PaymentStatus, e.Kind, e.Status)).ToList());
    }

    private IQueryable<Expense> Full() => db.Expenses.AsNoTracking()
        .Include(e => e.Category).Include(e => e.Supplier).Include(e => e.CreatedBy).Include(e => e.CancelledBy)
        .Include(e => e.Payments).ThenInclude(p => p.CreatedBy)
        .AsSplitQuery();

    private Task<Expense?> LoadAsync(Guid id) => Full().SingleOrDefaultAsync(e => e.Id == id);

    private string CleanDescription(string? value)
    {
        var clean = NameKey.Clean(value);
        if (clean.Length == 0) ModelState.AddModelError("description", "required");
        else if (clean.Length > Expense.DescriptionMaxLength) ModelState.AddModelError("description", "too_long");
        return clean;
    }

    // The person paid, from Gastos → Personas. New expenses only take active people.
    private async Task<Person?> FindPersonAsync(Guid? personId, bool required, bool mustBeActive = true)
    {
        if (personId is null)
        {
            if (required) ModelState.AddModelError("personId", "required");
            return null;
        }
        var person = await db.People.SingleOrDefaultAsync(p => p.Id == personId);
        if (person is null) ModelState.AddModelError("personId", "not_found");
        else if (mustBeActive && !person.IsActive) ModelState.AddModelError("personId", "inactive");
        return person;
    }

    private string? CleanNotes(string? value)
    {
        var clean = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (clean?.Length > Expense.NotesMaxLength) ModelState.AddModelError("notes", "too_long");
        return clean;
    }

    private decimal? ValidateAmount(decimal? amount)
    {
        if (amount is null)
        {
            ModelState.AddModelError("amount", "required");
            return null;
        }
        var rounded = Math.Round(amount.Value, 2, MidpointRounding.AwayFromZero);
        if (rounded <= 0) ModelState.AddModelError("amount", "must_be_positive");
        else if (rounded > ExpensePayments.MaxAmount) ModelState.AddModelError("amount", "too_large");
        return rounded;
    }
}
