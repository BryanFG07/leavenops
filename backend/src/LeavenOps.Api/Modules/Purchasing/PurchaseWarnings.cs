using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Purchasing;

// Warnings never block a purchase; they ask for confirmation to catch typos (25 instead of 250)
// and tickets captured twice.
public class PurchaseWarnings(AppDbContext db, IConfiguration config)
{
    public const string PriceChange = "price_change";
    public const string PossibleDuplicate = "possible_duplicate";

    private readonly decimal _threshold = config.GetValue("Purchasing:PriceWarningThreshold", 0.30m);

    public async Task<List<PurchaseWarning>> FindAsync(PurchasePreparer.PreparedPurchase purchase)
    {
        var warnings = new List<PurchaseWarning>();

        foreach (var line in purchase.Lines)
        {
            var change = PurchaseCalculator.CostChange(line.Ingredient.LastUnitCost, line.Calculation.UnitCost);
            if (change is not null && Math.Abs(change.Value) >= _threshold)
            {
                warnings.Add(new PurchaseWarning(PriceChange, line.LineNumber, line.Ingredient.Id,
                    line.Ingredient.LastUnitCost, line.Calculation.UnitCost));
            }
        }

        var total = purchase.Total;
        var duplicate = await db.Purchases.AsNoTracking()
            .Where(p => p.Status == PurchaseStatus.Confirmed
                        && p.SupplierId == purchase.Supplier.Id
                        && p.PurchasedOn == purchase.PurchasedOn
                        && p.Total == total)
            .OrderBy(p => p.Number)
            .Select(p => new { p.Id, p.Number })
            .FirstOrDefaultAsync();
        if (duplicate is not null)
        {
            warnings.Add(new PurchaseWarning(PossibleDuplicate, PurchaseId: duplicate.Id, Folio: Purchase.FormatFolio(duplicate.Number)));
        }

        return warnings;
    }
}
