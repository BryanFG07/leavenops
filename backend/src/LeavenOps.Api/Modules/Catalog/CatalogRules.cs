using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Catalog;

public static class CatalogRules
{
    // The base unit of an ingredient cannot change once something depends on it:
    // saved packages or any purchase line (even cancelled ones keep their history).
    public static async Task<bool> IsBaseUnitLockedAsync(AppDbContext db, Guid ingredientId) =>
        await db.Packages.AnyAsync(p => p.IngredientId == ingredientId)
        || await db.PurchaseItems.AnyAsync(i => i.IngredientId == ingredientId);
}
