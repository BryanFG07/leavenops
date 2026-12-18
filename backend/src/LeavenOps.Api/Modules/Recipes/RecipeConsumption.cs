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

    // Records the exits of every planned production and returns the names of the ingredients this
    // production took below zero (ones that were already negative are not reported again).
    // Ingredient stock only exists from the opening count on (E2): before it, production moves no ingredients,
    // but the recipe version and its cost are still kept on the production.
    // Global lock order: products, then the opening lock, then ingredients by id.
    public async Task<List<string>> ConsumeAsync(IReadOnlyCollection<Planned> planned, DateOnly today, Guid userId)
    {
        if (planned.Count == 0) return [];

        await ledger.LockOpeningAsync();
        var hasOpening = await ledger.OpeningDateAsync() is not null;
        var ingredients = await ledger.LockAsync(planned.SelectMany(p => p.Recipe.Items).Select(i => i.IngredientId));
        var before = ingredients.Values.ToDictionary(i => i.Id, i => i.CurrentStock);

        foreach (var (production, recipe) in planned)
        {
            decimal cost = 0m;
            var complete = true;
            foreach (var item in recipe.Items.OrderBy(i => i.LineNumber))
            {
                var ingredient = ingredients[item.IngredientId];
                var quantity = PortionOf(item, recipe, production.Quantity);
                var moves = hasOpening && ingredient.IsStockable && quantity != 0;
                // What moves is valued at the average, as its exit is; what does not move may use the last
                // purchase cost. Without either the cost is incomplete.
                var unitCost = moves ? ingredient.AverageCost : RecipeCosting.UnitCostOf(ingredient);
                if (unitCost is { } known) cost += quantity * known;
                else complete = false;

                if (moves) Take(ingredient, quantity, production, today, userId);
            }

            production.RecipeId = recipe.Id;
            production.IngredientsCost = complete ? Math.Round(cost, 2, MidpointRounding.AwayFromZero) : null;
        }

        return ingredients.Values.Where(i => before[i.Id] >= 0 && i.CurrentStock < 0)
            .OrderBy(i => i.Name).Select(i => i.Name).ToList();
    }

    // The opening count can be dated in the past. Productions recorded after that date but before the count was
    // saved moved no ingredients, so the count takes them out now, as it enters later purchases. The caller holds
    // the opening lock.
    public async Task ConsumeLaterProductionsAsync(DateOnly countedOn, Guid userId)
    {
        var productions = await db.ProductMovements
            .Where(m => m.Type == ProductMovementType.Production && m.RecipeId != null && m.BusinessDate > countedOn)
            .Where(m => !db.ProductMovements.Any(r => r.ReversesId == m.Id))
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .ToListAsync();
        if (productions.Count == 0) return;

        var recipeIds = productions.Select(m => m.RecipeId!.Value).Distinct().ToList();
        var recipes = await db.Recipes.AsNoTracking().Include(r => r.Items).Where(r => recipeIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
        var ingredients = await ledger.LockAsync(recipes.Values.SelectMany(r => r.Items).Select(i => i.IngredientId));
        foreach (var production in productions)
        {
            var recipe = recipes[production.RecipeId!.Value];
            foreach (var item in recipe.Items.OrderBy(i => i.LineNumber))
            {
                var ingredient = ingredients[item.IngredientId];
                var quantity = PortionOf(item, recipe, production.Quantity);
                if (ingredient.IsStockable && quantity != 0) Take(ingredient, quantity, production, production.BusinessDate, userId);
            }
        }
    }

    // Gives back what a production took, at the cost it was taken at. An ingredient that stopped being kept in
    // stock since then (allowed only at zero stock) gets nothing back: nobody could count or adjust that stock.
    public async Task ReturnAsync(Guid productionId, Guid userId, string reason)
    {
        // Taken before reading the exits: a backdated opening count running at the same time either sees this
        // reversal or has already written the exits that are read next.
        await ledger.LockOpeningAsync();
        var exits = await db.InventoryMovements
            .Where(m => m.SourceType == MovementSource.ProductMovement && m.SourceId == productionId && m.Type == MovementType.Production)
            .Where(m => !db.InventoryMovements.Any(r => r.ReversesId == m.Id))
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .ToListAsync();
        if (exits.Count == 0) return;

        var ingredients = await ledger.LockAsync(exits.Select(m => m.IngredientId));
        foreach (var exit in exits.Where(m => ingredients[m.IngredientId].IsStockable))
        {
            ledger.Reverse(ingredients[exit.IngredientId], exit, userId, reason);
        }
    }

    private static decimal PortionOf(RecipeItem item, Recipe recipe, int pieces) =>
        Math.Round(item.BaseQuantity * pieces / recipe.YieldPieces, 6, MidpointRounding.AwayFromZero);

    private void Take(LeavenOps.Api.Modules.Catalog.Ingredient ingredient, decimal quantity, ProductMovement production, DateOnly on, Guid userId) =>
        ledger.Record(ingredient, new InventoryLedger.Entry(MovementType.Production, -quantity, null, on,
            MovementSource.ProductMovement, production.Id, userId));
}
