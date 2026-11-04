using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Purchasing;

// Keeps ingredients.last_unit_cost / last_purchased_on in sync with the most recent
// confirmed purchase line (latest date, then highest folio, then last line).
public static class IngredientCostUpdater
{
    public static async Task RefreshAsync(AppDbContext db, IEnumerable<Guid> ingredientIds)
    {
        foreach (var ingredientId in ingredientIds.Distinct())
        {
            var latest = await db.PurchaseItems
                .Where(i => i.IngredientId == ingredientId && i.Purchase.Status == PurchaseStatus.Confirmed)
                .OrderByDescending(i => i.Purchase.PurchasedOn)
                .ThenByDescending(i => i.Purchase.Number)
                .ThenByDescending(i => i.LineNumber)
                .Select(i => new { i.UnitCost, i.Purchase.PurchasedOn })
                .FirstOrDefaultAsync();

            var ingredient = await db.Ingredients.SingleAsync(i => i.Id == ingredientId);
            ingredient.LastUnitCost = latest?.UnitCost;
            ingredient.LastPurchasedOn = latest?.PurchasedOn;
        }

        await db.SaveChangesAsync();
    }
}
