using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Sales;

// Sales queries for the admin (section 8.6). Only confirmed sales count; wholesale and counter
// (retail) sales are always shown apart.
[ApiController]
[Route("api/reports")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class ReportsController(AppDbContext db, BusinessClock clock) : ControllerBase
{
    public static readonly string[] GroupBys = ["day", "product", "method"];

    // GET /api/reports/sales?from=&to=&groupBy=day|product|method&wholesale=
    // By product, amounts are line amounts before the sale discount.
    [HttpGet("sales")]
    public async Task<ActionResult<SalesReportResponse>> Sales(DateOnly? from, DateOnly? to, string? groupBy, bool? wholesale)
    {
        var end = to ?? clock.Today;
        var start = from ?? end;
        var group = groupBy ?? "day";
        if (start > end) ModelState.AddModelError("from", "invalid_range");
        else if (end.DayNumber - start.DayNumber >= CashSessionsController.MaxHistoryDays) ModelState.AddModelError("from", "range_too_long");
        if (!GroupBys.Contains(group)) ModelState.AddModelError("groupBy", "invalid_value");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var inRange = db.Sales.AsNoTracking().Where(s => s.BusinessDate >= start && s.BusinessDate <= end);
        if (wholesale is not null) inRange = inRange.Where(s => s.IsWholesale == wholesale);
        var sales = inRange.Where(s => s.Status == SaleStatus.Confirmed);

        var totals = await sales
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Total = g.Sum(s => s.Total),
                Wholesale = g.Sum(s => s.IsWholesale ? s.Total : 0m),
            })
            .SingleOrDefaultAsync();
        var cancelled = await inRange.CountAsync(s => s.Status == SaleStatus.Cancelled);

        var rows = group switch
        {
            "day" => await ByDayAsync(sales),
            "product" => await ByProductAsync(sales),
            _ => await ByMethodAsync(sales),
        };

        var total = totals?.Total ?? 0m;
        var wholesaleTotal = totals?.Wholesale ?? 0m;
        return new SalesReportResponse(start, end, group, totals?.Count ?? 0, total, total - wholesaleTotal, wholesaleTotal, cancelled, rows);
    }

    private static async Task<List<SalesReportRow>> ByDayAsync(IQueryable<Sale> sales)
    {
        var rows = await sales
            .GroupBy(s => s.BusinessDate)
            .Select(g => new
            {
                Day = g.Key,
                Count = g.Count(),
                Pieces = g.Sum(s => s.Items.Sum(i => i.Quantity)),
                Amount = g.Sum(s => s.Total),
                Wholesale = g.Sum(s => s.IsWholesale ? s.Total : 0m),
            })
            .OrderBy(r => r.Day)
            .ToListAsync();
        return rows.Select(r => new SalesReportRow(r.Day.ToString("yyyy-MM-dd"), r.Day.ToString("yyyy-MM-dd"), r.Count, r.Pieces,
            r.Amount, r.Amount - r.Wholesale, r.Wholesale)).ToList();
    }

    private async Task<List<SalesReportRow>> ByProductAsync(IQueryable<Sale> sales)
    {
        var rows = await db.SaleItems.AsNoTracking()
            .Join(sales, i => i.SaleId, s => s.Id, (i, s) => new { Item = i, s.IsWholesale })
            .GroupBy(x => x.Item.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Count = g.Select(x => x.Item.SaleId).Distinct().Count(),
                Pieces = g.Sum(x => x.Item.Quantity),
                Amount = g.Sum(x => x.Item.Amount),
                Wholesale = g.Sum(x => x.IsWholesale ? x.Item.Amount : 0m),
            })
            .ToListAsync();
        var ids = rows.Select(r => r.ProductId).ToList();
        var names = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name);
        return rows
            .Select(r => new SalesReportRow(r.ProductId.ToString(), names[r.ProductId], r.Count, r.Pieces, r.Amount,
                r.Amount - r.Wholesale, r.Wholesale))
            .OrderByDescending(r => r.Amount).ThenBy(r => r.Label)
            .ToList();
    }

    private async Task<List<SalesReportRow>> ByMethodAsync(IQueryable<Sale> sales)
    {
        var rows = await db.SalePayments.AsNoTracking()
            .Join(sales, p => p.SaleId, s => s.Id, (p, s) => new { Payment = p, s.IsWholesale })
            .GroupBy(x => x.Payment.Method)
            .Select(g => new
            {
                Method = g.Key,
                Count = g.Count(),
                Amount = g.Sum(x => x.Payment.Amount),
                Wholesale = g.Sum(x => x.IsWholesale ? x.Payment.Amount : 0m),
            })
            .ToListAsync();
        return rows
            .Select(r => new SalesReportRow(r.Method, r.Method, r.Count, 0, r.Amount, r.Amount - r.Wholesale, r.Wholesale))
            .OrderBy(r => r.Key)
            .ToList();
    }
}
