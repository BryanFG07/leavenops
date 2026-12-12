using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Expenses;

public record RecurringExpenseRequest(Guid? CategoryId, string? Description, decimal? SuggestedAmount, int? DayOfMonth, string? Payee);

public record RecurringExpenseResponse(
    Guid Id, Guid CategoryId, string CategoryName, string Description, decimal SuggestedAmount, int DayOfMonth, string? Payee, bool IsActive)
{
    public static RecurringExpenseResponse From(RecurringExpense r) =>
        new(r.Id, r.CategoryId, r.Category.Name, r.Description, r.SuggestedAmount, r.DayOfMonth, r.Payee, r.IsActive);
}

// A template proposed this month: not yet recorded nor skipped.
public record DueRecurringExpenseResponse(RecurringExpenseResponse Template, string Period, DateOnly SuggestedDate);

// Monthly templates (section 5.3). They only propose; the admin confirms with POST /api/expenses.
[ApiController]
[Route("api/recurring-expenses")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class RecurringExpensesController(AppDbContext db, BusinessClock clock) : ControllerBase
{
    // GET /api/recurring-expenses
    [HttpGet]
    public async Task<IEnumerable<RecurringExpenseResponse>> Index()
    {
        var rows = await db.RecurringExpenses.AsNoTracking().Include(r => r.Category)
            .OrderBy(r => r.DayOfMonth).ThenBy(r => r.Description).ToListAsync();
        return rows.Select(RecurringExpenseResponse.From);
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
    // Active templates whose day has arrived this month (all of them for a past month), without a
    // confirmed expense for that month and not skipped.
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

        var period = start.ToString("yyyy-MM");
        var isCurrent = start.Year == today.Year && start.Month == today.Month;
        var recorded = db.Expenses.Where(e => e.Period == period && e.Status == ExpenseStatus.Confirmed).Select(e => e.RecurringExpenseId);
        var skipped = db.RecurringExpenseSkips.Where(s => s.Period == period).Select(s => (Guid?)s.RecurringExpenseId);
        var templates = await db.RecurringExpenses.AsNoTracking().Include(r => r.Category)
            .Where(r => r.IsActive && (!isCurrent || r.DayOfMonth <= today.Day))
            .Where(r => !recorded.Contains(r.Id) && !skipped.Contains(r.Id))
            .OrderBy(r => r.DayOfMonth).ThenBy(r => r.Description)
            .ToListAsync();

        return templates.Select(r =>
        {
            var date = start.AddDays(r.DayOfMonth - 1);
            return new DueRecurringExpenseResponse(RecurringExpenseResponse.From(r), period, date > today ? today : date);
        }).ToList();
    }

    // POST /api/recurring-expenses/{id}/skip?month=yyyy-MM ("Omitir este mes")
    [HttpPost("{id:guid}/skip")]
    public async Task<IActionResult> Skip(Guid id, string? month)
    {
        if (!await db.RecurringExpenses.AnyAsync(r => r.Id == id)) return NotFound();
        var (start, error) = ParseMonth(month, clock.Today);
        if (error is not null)
        {
            ModelState.AddModelError("month", error);
            return ValidationProblem(ModelState);
        }

        var period = start.ToString("yyyy-MM");
        if (!await db.RecurringExpenseSkips.AnyAsync(s => s.RecurringExpenseId == id && s.Period == period))
        {
            db.RecurringExpenseSkips.Add(new RecurringExpenseSkip
            {
                RecurringExpenseId = id,
                Period = period,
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

        if (request.DayOfMonth is null) ModelState.AddModelError("dayOfMonth", "required");
        else if (request.DayOfMonth is < 1 or > 28) ModelState.AddModelError("dayOfMonth", "invalid_day");

        var payee = NameKey.Clean(request.Payee);
        if (payee.Length > Expense.PayeeMaxLength) ModelState.AddModelError("payee", "too_long");
        if (!ModelState.IsValid) return false;

        template.CategoryId = category!.Id;
        template.Description = description;
        template.SuggestedAmount = amount;
        template.DayOfMonth = request.DayOfMonth!.Value;
        template.Payee = payee.Length == 0 ? null : payee;
        return true;
    }

    private async Task<RecurringExpenseResponse> ResponseAsync(Guid id) =>
        RecurringExpenseResponse.From(await db.RecurringExpenses.AsNoTracking().Include(r => r.Category).SingleAsync(r => r.Id == id));
}
