using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Expenses;

// Frequency defaults to monthly. Monthly uses DayOfMonth (1-28); weekly uses DayOfWeek (1 = Monday ... 7 = Sunday).
public record RecurringExpenseRequest(
    Guid? CategoryId, string? Description, decimal? SuggestedAmount, int? DayOfMonth, Guid? PersonId,
    string? Frequency = null, int? DayOfWeek = null);

public record RecurringExpenseResponse(
    Guid Id, Guid CategoryId, string CategoryName, string Description, decimal SuggestedAmount, string Frequency,
    int? DayOfMonth, int? DayOfWeek, Guid? PersonId, string? Payee, bool IsActive)
{
    public static RecurringExpenseResponse From(RecurringExpense r) =>
        new(r.Id, r.CategoryId, r.Category.Name, r.Description, r.SuggestedAmount, r.Frequency, r.DayOfMonth, r.DayOfWeek,
            r.PersonId, r.Person?.Name, r.IsActive);
}

// A template proposed now: not yet recorded nor skipped in its period (a month, or an ISO week).
public record DueRecurringExpenseResponse(RecurringExpenseResponse Template, string Period, DateOnly SuggestedDate);

// Monthly and weekly templates (section 5.3). They only propose; the admin confirms with POST /api/expenses.
[ApiController]
[Route("api/recurring-expenses")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class RecurringExpensesController(AppDbContext db, BusinessClock clock) : ControllerBase
{
    // GET /api/recurring-expenses
    [HttpGet]
    public async Task<IEnumerable<RecurringExpenseResponse>> Index()
    {
        var rows = await db.RecurringExpenses.AsNoTracking().Include(r => r.Category).Include(r => r.Person).ToListAsync();
        return rows
            .OrderBy(r => r.Frequency == RecurringFrequency.Weekly ? 0 : 1)
            .ThenBy(r => r.DayOfWeek ?? r.DayOfMonth).ThenBy(r => r.Description)
            .Select(RecurringExpenseResponse.From);
    }

    // POST /api/recurring-expenses
    [HttpPost]
    public async Task<ActionResult<RecurringExpenseResponse>> Store(RecurringExpenseRequest request)
    {
        var template = new RecurringExpense { Description = string.Empty };
        if (!await ApplyAsync(template, request)) return ValidationProblem(ModelState);
        db.RecurringExpenses.Add(template);
        await db.SaveChangesAsync();
        return Created($"/api/recurring-expenses/{template.Id}", await ResponseAsync(template.Id));
    }

    // PUT /api/recurring-expenses/{id}
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<RecurringExpenseResponse>> Update(Guid id, RecurringExpenseRequest request)
    {
        var template = await db.RecurringExpenses.SingleOrDefaultAsync(r => r.Id == id);
        if (template is null) return NotFound();
        if (!await ApplyAsync(template, request)) return ValidationProblem(ModelState);
        await db.SaveChangesAsync();
        return await ResponseAsync(id);
    }

    // PATCH /api/recurring-expenses/{id}/active
    [HttpPatch("{id:guid}/active")]
    public async Task<ActionResult<RecurringExpenseResponse>> SetActive(Guid id, Catalog.SetActiveRequest request)
    {
        var template = await db.RecurringExpenses.SingleOrDefaultAsync(r => r.Id == id);
        if (template is null) return NotFound();
        if (request.IsActive is null)
        {
            ModelState.AddModelError("isActive", "required");
            return ValidationProblem(ModelState);
        }
        template.IsActive = request.IsActive.Value;
        await db.SaveChangesAsync();
        return await ResponseAsync(id);
    }

    // GET /api/recurring-expenses/due?month=yyyy-MM
    // Monthly templates whose day has arrived this month (all of them for a past month), and weekly
    // templates whose weekday has arrived this week (Monday to Sunday, current week only), without a
    // confirmed expense or a skip in their period.
    [HttpGet("due")]
    public async Task<ActionResult<IEnumerable<DueRecurringExpenseResponse>>> Due(string? month)
    {
        var today = clock.Today;
        var (start, error) = ParseMonth(month, today);
        if (error is not null)
        {
            ModelState.AddModelError("month", error);
            return ValidationProblem(ModelState);
        }

        var isCurrentMonth = start.Year == today.Year && start.Month == today.Month;
        var monthPeriod = RecurringFrequency.PeriodOf(RecurringFrequency.Monthly, start);
        var weekPeriod = RecurringFrequency.PeriodOf(RecurringFrequency.Weekly, today);
        var weekStart = today.AddDays(1 - RecurringFrequency.IsoDay(today));
        var periods = new[] { monthPeriod, weekPeriod };

        var templates = await db.RecurringExpenses.AsNoTracking().Include(r => r.Category).Include(r => r.Person).Where(r => r.IsActive).ToListAsync();
        var ids = templates.Select(t => t.Id).ToList();
        var recorded = await db.Expenses
            .Where(e => e.RecurringExpenseId != null && ids.Contains(e.RecurringExpenseId.Value) && e.Status == ExpenseStatus.Confirmed
                && periods.Contains(e.Period!))
            .Select(e => new { Id = e.RecurringExpenseId!.Value, Period = e.Period! })
            .ToListAsync();
        var skipped = await db.RecurringExpenseSkips
            .Where(s => ids.Contains(s.RecurringExpenseId) && periods.Contains(s.Period))
            .Select(s => new { Id = s.RecurringExpenseId, s.Period })
            .ToListAsync();
        var done = recorded.Concat(skipped).Select(x => (x.Id, x.Period)).ToHashSet();

        var due = new List<DueRecurringExpenseResponse>();
        foreach (var t in templates)
        {
            if (t.Frequency == RecurringFrequency.Weekly)
            {
                if (!isCurrentMonth || t.DayOfWeek > RecurringFrequency.IsoDay(today) || done.Contains((t.Id, weekPeriod))) continue;
                due.Add(new DueRecurringExpenseResponse(RecurringExpenseResponse.From(t), weekPeriod, weekStart.AddDays(t.DayOfWeek!.Value - 1)));
            }
            else
            {
                if ((isCurrentMonth && t.DayOfMonth > today.Day) || done.Contains((t.Id, monthPeriod))) continue;
                var date = start.AddDays(t.DayOfMonth!.Value - 1);
                due.Add(new DueRecurringExpenseResponse(RecurringExpenseResponse.From(t), monthPeriod, date > today ? today : date));
            }
        }
        return due.OrderBy(d => d.SuggestedDate).ThenBy(d => d.Template.Description).ToList();
    }

    // POST /api/recurring-expenses/{id}/skip?period=yyyy-MM|yyyy-Www ("Omitir este mes / esta semana").
    // `month` is still accepted for monthly templates.
    [HttpPost("{id:guid}/skip")]
    public async Task<IActionResult> Skip(Guid id, string? period, string? month)
    {
        var template = await db.RecurringExpenses.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id);
        if (template is null) return NotFound();

        var today = clock.Today;
        var value = period ?? month;
        string key;
        if (template.Frequency == RecurringFrequency.Weekly)
        {
            key = string.IsNullOrWhiteSpace(value) ? RecurringFrequency.PeriodOf(RecurringFrequency.Weekly, today) : value.Trim();
            if (!IsWeekPeriod(key)) ModelState.AddModelError("period", "invalid_value");
        }
        else
        {
            var (start, error) = ParseMonth(value, today);
            if (error is not null) ModelState.AddModelError("period", error);
            key = RecurringFrequency.PeriodOf(RecurringFrequency.Monthly, start);
        }
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        if (!await db.RecurringExpenseSkips.AnyAsync(s => s.RecurringExpenseId == id && s.Period == key))
        {
            db.RecurringExpenseSkips.Add(new RecurringExpenseSkip
            {
                RecurringExpenseId = id,
                Period = key,
                CreatedById = AuthClaims.GetUserId(User)!.Value,
                CreatedAt = clock.UtcNow,
            });
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                // Skipped twice at once: the first one is enough.
            }
        }
        return NoContent();
    }

    private static bool IsWeekPeriod(string value) =>
        value.Length == 8 && int.TryParse(value[..4], out _) && value[4..6] == "-W" && int.TryParse(value[6..], out var w) && w is >= 1 and <= 53;

    private static (DateOnly Start, string? Error) ParseMonth(string? month, DateOnly today)
    {
        var current = new DateOnly(today.Year, today.Month, 1);
        if (string.IsNullOrWhiteSpace(month)) return (current, null);
        if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out var start)) return (current, "invalid_value");
        return start > current ? (current, "future_date") : (start, null);
    }

    private async Task<bool> ApplyAsync(RecurringExpense template, RecurringExpenseRequest request)
    {
        var category = request.CategoryId is null ? null : await db.ExpenseCategories.SingleOrDefaultAsync(c => c.Id == request.CategoryId);
        if (category is null) ModelState.AddModelError("categoryId", request.CategoryId is null ? "required" : "not_found");

        var description = NameKey.Clean(request.Description);
        if (description.Length == 0) ModelState.AddModelError("description", "required");
        else if (description.Length > Expense.DescriptionMaxLength) ModelState.AddModelError("description", "too_long");

        decimal amount = 0;
        if (request.SuggestedAmount is null) ModelState.AddModelError("suggestedAmount", "required");
        else
        {
            amount = Math.Round(request.SuggestedAmount.Value, 2, MidpointRounding.AwayFromZero);
            if (amount <= 0) ModelState.AddModelError("suggestedAmount", "must_be_positive");
            else if (amount > ExpensePayments.MaxAmount) ModelState.AddModelError("suggestedAmount", "too_large");
        }

        var frequency = request.Frequency ?? RecurringFrequency.Monthly;
        if (!RecurringFrequency.IsValid(frequency)) ModelState.AddModelError("frequency", "invalid_value");
        else if (frequency == RecurringFrequency.Monthly)
        {
            if (request.DayOfMonth is null) ModelState.AddModelError("dayOfMonth", "required");
            else if (request.DayOfMonth is < 1 or > 28) ModelState.AddModelError("dayOfMonth", "invalid_day");
        }
        else
        {
            if (request.DayOfWeek is null) ModelState.AddModelError("dayOfWeek", "required");
            else if (request.DayOfWeek is < 1 or > 7) ModelState.AddModelError("dayOfWeek", "invalid_weekday");
        }

        // A wage template always says who it pays, like a wage expense.
        if (request.PersonId is null && category?.Id == ExpenseCategory.WagesId) ModelState.AddModelError("personId", "required");
        else if (request.PersonId is not null && !await db.People.AnyAsync(p => p.Id == request.PersonId && p.IsActive))
        {
            ModelState.AddModelError("personId", "not_found");
        }
        if (!ModelState.IsValid) return false;

        template.CategoryId = category!.Id;
        template.Description = description;
        template.SuggestedAmount = amount;
        template.Frequency = frequency;
        template.DayOfMonth = frequency == RecurringFrequency.Monthly ? request.DayOfMonth : null;
        template.DayOfWeek = frequency == RecurringFrequency.Weekly ? request.DayOfWeek : null;
        template.PersonId = request.PersonId;
        return true;
    }

    private async Task<RecurringExpenseResponse> ResponseAsync(Guid id) =>
        RecurringExpenseResponse.From(await db.RecurringExpenses.AsNoTracking().Include(r => r.Category).Include(r => r.Person).SingleAsync(r => r.Id == id));
}
