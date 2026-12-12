using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Sales;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Expenses;

public record ExpenseReportRow(string Key, string Label, string? Type, int Count, decimal Amount, decimal Paid, decimal Pending);

public record ExpenseReportResponse(
    DateOnly From,
    DateOnly To,
    string GroupBy,
    decimal OperatingTotal,
    decimal NonOperatingTotal,
    decimal Paid,
    decimal Pending,
    List<ExpenseReportRow> Rows);

// Expenses by category or month, by expense date (section 8.5). Only confirmed expenses count;
// operating and non-operating are always shown apart.
[ApiController]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class ExpenseReportsController(AppDbContext db, BusinessClock clock) : ControllerBase
{
    // GET /api/reports/expenses?from=&to=&groupBy=category|month
    [HttpGet("/api/reports/expenses")]
    public async Task<ActionResult<ExpenseReportResponse>> Index(DateOnly? from, DateOnly? to, string? groupBy)
    {
        var today = clock.Today;
        var start = from ?? new DateOnly(today.Year, today.Month, 1);
        var end = to ?? today;
        var group = groupBy ?? "category";
        if (start > end) ModelState.AddModelError("from", "invalid_range");
        else if (end.DayNumber - start.DayNumber >= CashSessionsController.MaxHistoryDays) ModelState.AddModelError("from", "range_too_long");
        if (group is not ("category" or "month")) ModelState.AddModelError("groupBy", "invalid_value");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var rows = await db.Expenses.AsNoTracking()
            .Where(e => e.Status == ExpenseStatus.Confirmed && e.IncurredOn >= start && e.IncurredOn <= end)
            .Select(e => new { e.CategoryId, CategoryName = e.Category.Name, e.Category.Type, e.IncurredOn, e.Amount, e.PaidAmount })
            .ToListAsync();

        var grouped = group == "category"
            ? rows.GroupBy(r => r.CategoryId)
                .Select(g => new ExpenseReportRow(g.Key.ToString(), g.First().CategoryName, g.First().Type, g.Count(),
                    g.Sum(r => r.Amount), g.Sum(r => r.PaidAmount), g.Sum(r => r.Amount - r.PaidAmount)))
                .OrderByDescending(r => r.Amount).ThenBy(r => r.Label)
            : rows.GroupBy(r => r.IncurredOn.ToString("yyyy-MM"))
                .Select(g => new ExpenseReportRow(g.Key, g.Key, null, g.Count(),
                    g.Sum(r => r.Amount), g.Sum(r => r.PaidAmount), g.Sum(r => r.Amount - r.PaidAmount)))
                .OrderBy(r => r.Key);

        return new ExpenseReportResponse(start, end, group,
            rows.Where(r => r.Type == ExpenseCategoryType.Operating).Sum(r => r.Amount),
            rows.Where(r => r.Type == ExpenseCategoryType.NonOperating).Sum(r => r.Amount),
            rows.Sum(r => r.PaidAmount),
            rows.Sum(r => r.Amount - r.PaidAmount),
            grouped.ToList());
    }
}
