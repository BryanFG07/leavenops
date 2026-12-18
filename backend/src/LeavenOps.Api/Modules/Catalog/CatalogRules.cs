using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Catalog;

public static class CatalogRules
{
    // The base unit of an ingredient cannot change once something depends on it:
    // saved packages, any purchase line (even cancelled ones keep their history), recipe lines (their base
    // quantity is stored in this unit) or inventory movements (stock and average are in this unit).
    public static async Task<bool> IsBaseUnitLockedAsync(AppDbContext db, Guid ingredientId) =>
        await db.Packages.AnyAsync(p => p.IngredientId == ingredientId)
        || await db.PurchaseItems.AnyAsync(i => i.IngredientId == ingredientId)
        || await db.RecipeItems.AnyAsync(i => i.IngredientId == ingredientId)
        || await db.InventoryMovements.AnyAsync(m => m.IngredientId == ingredientId);
}
