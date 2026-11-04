using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Purchasing;

// Keeps ingredients.last_unit_cost / last_purchased_on in sync with the most recent
// confirmed purchase line (latest date, then highest folio, then last line).
// Must run inside the caller's transaction: it locks the ingredient rows (in id order, so two
// purchases never deadlock) and the second of two concurrent writers sees the first one's lines.
public static class IngredientCostUpdater
{
    public static async Task RefreshAsync(AppDbContext db, IEnumerable<Guid> ingredientIds)
    {
        var ids = ingredientIds.Distinct().Order().ToArray();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM ingredients WHERE id = ANY({ids}) ORDER BY id FOR UPDATE");

        foreach (var ingredientId in ids)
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
