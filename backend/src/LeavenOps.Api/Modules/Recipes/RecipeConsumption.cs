using LeavenOps.Api.Modules.Inventory;
using LeavenOps.Api.Modules.Production;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Recipes;

// Takes the ingredients of the current recipe out of inventory when a product is produced, and gives them
// back when that production is reversed (P2). Products without a recipe are untouched. Never blocks:
// an ingredient may go negative, and the caller only warns about it (P7).
public class RecipeConsumption(AppDbContext db, InventoryLedger ledger)
{
    public record Planned(ProductMovement Production, Recipe Recipe);

    // The current recipe of each product, read under the product locks the caller already holds, so a
    // recipe saved at the same time cannot change between reading and recording.
    public async Task<Dictionary<Guid, Recipe>> CurrentRecipesAsync(IEnumerable<Guid> productIds)
    {
        var ids = productIds.ToList();
        return await db.Recipes.AsNoTracking().Include(r => r.Items)
            .Where(r => ids.Contains(r.ProductId) && r.RetiredAt == null)
            .ToDictionaryAsync(r => r.ProductId);
    }

    // Records the exits of every planned production and returns the names of the ingredients left below zero.
    // Ingredient stock only exists from the opening count on (E2): before it, production moves no ingredients,
    // but the recipe version and its cost are still kept on the production.
    public async Task<List<string>> ConsumeAsync(IReadOnlyCollection<Planned> planned, DateOnly today, Guid userId)
    {
        if (planned.Count == 0) return [];

        // Same order as purchases and counts (opening lock, then ingredients) so they never deadlock.
        await ledger.LockOpeningAsync();
        var hasOpening = await ledger.OpeningDateAsync() is not null;
        var ingredients = await ledger.LockAsync(planned.SelectMany(p => p.Recipe.Items).Select(i => i.IngredientId));

        var touched = new HashSet<Guid>();
        foreach (var (production, recipe) in planned)
        {
            decimal cost = 0m;
            var complete = true;
            foreach (var item in recipe.Items.OrderBy(i => i.LineNumber))
            {
                var ingredient = ingredients[item.IngredientId];
                var quantity = Math.Round(item.BaseQuantity * production.Quantity / recipe.YieldPieces, 6, MidpointRounding.AwayFromZero);
                if (RecipeCosting.UnitCostOf(ingredient) is { } unitCost) cost += quantity * unitCost;
                else complete = false;

                if (!hasOpening || !ingredient.IsStockable || quantity == 0) continue;
                ledger.Record(ingredient, new InventoryLedger.Entry(MovementType.Production, -quantity, null, today,
                    MovementSource.ProductMovement, production.Id, userId));
                touched.Add(ingredient.Id);
            }

            production.RecipeId = recipe.Id;
            production.IngredientsCost = complete ? Math.Round(cost, 2, MidpointRounding.AwayFromZero) : null;
        }

        return ingredients.Values.Where(i => touched.Contains(i.Id) && i.CurrentStock < 0)
            .OrderBy(i => i.Name).Select(i => i.Name).ToList();
    }

    // Gives back what a production took, at the cost it was taken at.
    public async Task ReturnAsync(Guid productionId, Guid userId, string reason)
    {
        var exits = await db.InventoryMovements
            .Where(m => m.SourceType == MovementSource.ProductMovement && m.SourceId == productionId && m.Type == MovementType.Production)
            .Where(m => !db.InventoryMovements.Any(r => r.ReversesId == m.Id))
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .ToListAsync();
        if (exits.Count == 0) return;

        var ingredients = await ledger.LockAsync(exits.Select(m => m.IngredientId));
        foreach (var exit in exits)
        {
            ledger.Reverse(ingredients[exit.IngredientId], exit, userId, reason);
        }
    }
}
