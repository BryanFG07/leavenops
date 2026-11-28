using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Sales;

public static class CashSessionSummary
{
    public record Totals(int SalesCount, decimal CashSales, decimal TransferSales, decimal Withdrawals, decimal Deposits)
    {
        // Section 5.4: opening + cash of confirmed sales + deposits − withdrawals.
        public decimal ExpectedCash(decimal openingAmount) => openingAmount + CashSales + Deposits - Withdrawals;
    }

    // Running totals of a register. Cancelled sales do not count. For a closed register, a sale
    // cancelled after the close-out still counts, so the breakdown matches the frozen expected cash.
    public static async Task<Totals> LoadTotalsAsync(AppDbContext db, Guid sessionId, DateTime? closedAt = null)
    {
        var confirmed = db.Sales.Where(s => s.CashSessionId == sessionId
            && (s.Status == SaleStatus.Confirmed || (closedAt != null && s.CancelledAt > closedAt)));
        var salesCount = await confirmed.CountAsync();
        var payments = await confirmed.SelectMany(s => s.Payments)
            .GroupBy(p => p.Method)
            .Select(g => new { Method = g.Key, Amount = g.Sum(p => p.Amount) })
            .ToListAsync();
        var movements = await db.CashMovements.Where(m => m.CashSessionId == sessionId)
            .GroupBy(m => m.Type)
            .Select(g => new { Type = g.Key, Amount = g.Sum(m => m.Amount) })
            .ToListAsync();

        return new Totals(
            salesCount,
            payments.SingleOrDefault(p => p.Method == SalePaymentMethod.Cash)?.Amount ?? 0m,
            payments.SingleOrDefault(p => p.Method == SalePaymentMethod.Transfer)?.Amount ?? 0m,
            movements.SingleOrDefault(m => m.Type == CashMovementType.Withdrawal)?.Amount ?? 0m,
            movements.SingleOrDefault(m => m.Type == CashMovementType.Deposit)?.Amount ?? 0m);
    }

    // Expects OpenedBy (and ClosedBy when closed) to be loaded. With hideOpenCash, an open
    // register's cash sales are left out (the cashier's blind count, D21).
    public static async Task<CashSessionResponse> ToResponseAsync(AppDbContext db, CashSession s, bool hideOpenCash = false)
    {
        var t = await LoadTotalsAsync(db, s.Id, s.ClosedAt);
        decimal? cashSales = hideOpenCash && s.Status == CashSessionStatus.Open ? null : t.CashSales;
        return new CashSessionResponse(
            s.Id, s.Number, s.Folio, s.BusinessDate, s.Status, s.OpenedAt, s.OpenedBy.Name, s.OpeningAmount,
            t.SalesCount, cashSales, t.TransferSales, t.Withdrawals, t.Deposits,
            s.ClosedAt, s.ClosedBy?.Name, s.ExpectedCash, s.CountedCash, s.Difference, s.Notes);
    }
}

public static class CashAmounts
{
    // Rounds to cents and checks the range. Zero is only valid where stated (an empty opening float).
    public static decimal? Validate(string field, decimal? amount, ModelStateDictionary errors, bool allowZero = false)
    {
        if (amount is null)
        {
            errors.AddModelError(field, "required");
            return null;
        }

        var rounded = Math.Round(amount.Value, 2, MidpointRounding.AwayFromZero);
        if (rounded < 0 || (rounded == 0 && !allowZero)) errors.AddModelError(field, "must_be_positive");
        else if (rounded > CashSessionsController.MaxAmount) errors.AddModelError(field, "too_large");
        return rounded;
    }
}
