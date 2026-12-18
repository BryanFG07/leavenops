using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Sales;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Recipes;

// Recipes, their cost and margins are admin-only (P3).
[ApiController]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class RecipesController(AppDbContext db, BusinessClock clock) : ControllerBase
{
    public const decimal MaxQuantity = 100_000m;
    // At most 100 base units (kg, L or pieces) per piece produced, so a full production day can never
    // overflow the stock and cost columns of the ledgers.
    public const decimal MaxPerPiece = 100m;

    // GET /api/products/{productId}/recipe
    // The current version with its cost; 204 when the product has no recipe.
    [HttpGet("/api/products/{productId:guid}/recipe")]
    public async Task<ActionResult<RecipeResponse>> Current(Guid productId)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId)) return NotFound();
        var id = await db.Recipes.Where(r => r.ProductId == productId && r.RetiredAt == null).Select(r => (Guid?)r.Id).SingleOrDefaultAsync();
        return id is null ? NoContent() : await LoadAsync(id.Value);
    }

    // GET /api/products/{productId}/recipe/versions
    [HttpGet("/api/products/{productId:guid}/recipe/versions")]
    public async Task<ActionResult<List<RecipeVersionResponse>>> Versions(Guid productId)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId)) return NotFound();
        return await db.Recipes.AsNoTracking()
            .Where(r => r.ProductId == productId)
            .OrderByDescending(r => r.Version)
            .Select(r => new RecipeVersionResponse(r.Id, r.Version, r.YieldPieces, r.Items.Count, r.RetiredAt == null,
                r.CreatedAt, r.RetiredAt, r.CreatedBy.Name))
            .ToListAsync();
    }

    // GET /api/recipes/{id}
    // Any version, current or old, costed at today's averages.
    [HttpGet("/api/recipes/{id:guid}")]
    public async Task<ActionResult<RecipeResponse>> Show(Guid id) =>
        await db.Recipes.AnyAsync(r => r.Id == id) ? await LoadAsync(id) : NotFound();

    // GET /api/recipes/costs
    // Cost per piece and margins of every product with a current recipe.
    [HttpGet("/api/recipes/costs")]
    public async Task<List<RecipeCostResponse>> Costs()
    {
        var recipes = await db.Recipes.AsNoTracking()
            .Where(r => r.RetiredAt == null)
            .Select(r => new
            {
                r.ProductId, r.Version, r.YieldPieces, r.Product.CurrentPrice, r.Product.WholesalePrice,
                Lines = r.Items.Select(i => new RecipeCosting.Line(i.BaseQuantity, i.Ingredient.AverageCost ?? i.Ingredient.LastUnitCost)).ToList(),
            })
            .ToListAsync();
        return recipes.Select(r =>
        {
            var cost = RecipeCosting.Calculate(r.Lines, r.YieldPieces, r.CurrentPrice, r.WholesalePrice);
            return new RecipeCostResponse(r.ProductId, r.Version, r.YieldPieces, cost.PieceCost, cost.IsComplete, cost.Margin, cost.WholesaleMargin);
        }).ToList();
    }

    // PUT /api/products/{productId}/recipe
    // Creates the recipe, edits the current version when no production used it, or creates the next
    // version when one did (P5).
    [HttpPut("/api/products/{productId:guid}/recipe")]
    public async Task<ActionResult<RecipeResponse>> Save(Guid productId, SaveRecipeRequest request)
    {
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (notes?.Length > Recipe.NotesMaxLength) ModelState.AddModelError("notes", "too_long");
        if (request.YieldPieces is not { } yield) ModelState.AddModelError("yieldPieces", "required");
        else if (yield < 1) ModelState.AddModelError("yieldPieces", "must_be_positive");
        else if (yield > Recipe.MaxYield) ModelState.AddModelError("yieldPieces", "too_large");
        var items = await ValidateItemsAsync(request);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync();
        // The product row serializes recipe changes with productions that read its current version.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM products WHERE id = {productId} FOR UPDATE");
        if (!await db.Products.AnyAsync(p => p.Id == productId)) return NotFound();

        var userId = AuthClaims.GetUserId(User)!.Value;
        var current = await db.Recipes.Include(r => r.Items).SingleOrDefaultAsync(r => r.ProductId == productId && r.RetiredAt == null);
        Recipe recipe;
        if (current is not null && !await IsUsedAsync(current.Id))
        {
            // Nobody produced with it yet: edit in place.
            db.RecipeItems.RemoveRange(current.Items);
            await db.SaveChangesAsync();
            current.YieldPieces = request.YieldPieces!.Value;
            current.Notes = notes;
            current.CreatedById = userId;
            current.CreatedAt = clock.UtcNow;
            recipe = current;
        }
        else
        {
            if (current is not null) current.RetiredAt = clock.UtcNow;
            var last = await db.Recipes.Where(r => r.ProductId == productId).MaxAsync(r => (int?)r.Version) ?? 0;
            recipe = new Recipe
            {
                ProductId = productId,
                Version = last + 1,
                YieldPieces = request.YieldPieces!.Value,
                Notes = notes,
                CreatedById = userId,
                CreatedAt = clock.UtcNow,
            };
            db.Recipes.Add(recipe);
            // The old version must be retired before the new one becomes current (unique index).
            await db.SaveChangesAsync();
        }

        foreach (var (item, index) in items!.Select((item, index) => (item, index)))
        {
            db.RecipeItems.Add(new RecipeItem
            {
                RecipeId = recipe.Id,
                LineNumber = index + 1,
                IngredientId = item.Ingredient.Id,
                Quantity = item.Quantity,
                UnitId = item.Unit.Id,
                BaseQuantity = item.BaseQuantity,
            });
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        db.ChangeTracker.Clear();
        return await LoadAsync(recipe.Id);
    }

    // DELETE /api/products/{productId}/recipe
    // Retires the current version (it is kept as history); the product works without a recipe again.
    [HttpDelete("/api/products/{productId:guid}/recipe")]
    public async Task<IActionResult> Remove(Guid productId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM products WHERE id = {productId} FOR UPDATE");
        var current = await db.Recipes.SingleOrDefaultAsync(r => r.ProductId == productId && r.RetiredAt == null);
        if (current is null) return NotFound();
        current.RetiredAt = clock.UtcNow;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    private record ValidItem(Ingredient Ingredient, Unit Unit, decimal Quantity, decimal BaseQuantity);

    private async Task<List<ValidItem>?> ValidateItemsAsync(SaveRecipeRequest request)
    {
        var items = request.Items;
        if (items is null || items.Count == 0)
        {
            ModelState.AddModelError("items", "required");
            return null;
        }
        if (items.Count > Recipe.MaxItems)
        {
            ModelState.AddModelError("items", "too_many");
            return null;
        }

        var ingredientIds = items.Where(i => i.IngredientId is not null).Select(i => i.IngredientId!.Value).Distinct().ToList();
        var ingredients = await db.Ingredients.AsNoTracking().Include(i => i.BaseUnit)
            .Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
        var units = await db.Units.AsNoTracking().ToDictionaryAsync(u => u.Id);
        var result = new List<ValidItem>();
        var seen = new HashSet<Guid>();
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var prefix = $"items[{index}]";
            Ingredient? ingredient = null;
            if (item.IngredientId is null) ModelState.AddModelError($"{prefix}.ingredientId", "required");
            else if (!ingredients.TryGetValue(item.IngredientId.Value, out ingredient)) ModelState.AddModelError($"{prefix}.ingredientId", "not_found");
            else if (!ingredient.IsActive) ModelState.AddModelError($"{prefix}.ingredientId", "inactive");
            else if (!seen.Add(ingredient.Id)) ModelState.AddModelError($"{prefix}.ingredientId", "duplicate");

            var quantity = item.Quantity is null ? (decimal?)null : Math.Round(item.Quantity.Value, 6, MidpointRounding.AwayFromZero);
            if (quantity is null) ModelState.AddModelError($"{prefix}.quantity", "required");
            else if (quantity <= 0) ModelState.AddModelError($"{prefix}.quantity", "must_be_positive");
            else if (quantity > MaxQuantity) ModelState.AddModelError($"{prefix}.quantity", "too_large");

            Unit? unit = null;
            if (item.UnitId is null) ModelState.AddModelError($"{prefix}.unitId", "required");
            else if (!units.TryGetValue(item.UnitId.Value, out unit)) ModelState.AddModelError($"{prefix}.unitId", "not_found");
            else if (ingredient is not null && !UnitConverter.AreCompatible(unit, ingredient.BaseUnit))
            {
                ModelState.AddModelError($"{prefix}.unitId", "incompatible_unit");
            }

            if (ingredient is null || unit is null || quantity is not > 0 || !ModelState.IsValid) continue;
            var baseQuantity = Math.Round(quantity.Value * UnitConverter.FactorTo(unit, ingredient.BaseUnit), 6, MidpointRounding.AwayFromZero);
            if (baseQuantity <= 0) ModelState.AddModelError($"{prefix}.quantity", "too_small");
            else if (request.YieldPieces is >= 1 and var pieces && baseQuantity / pieces > MaxPerPiece)
            {
                ModelState.AddModelError($"{prefix}.quantity", "too_much_per_piece");
            }
            else result.Add(new ValidItem(ingredient, unit, quantity.Value, baseQuantity));
        }
        return ModelState.IsValid ? result : null;
    }

    private Task<bool> IsUsedAsync(Guid recipeId) => db.ProductMovements.AnyAsync(m => m.RecipeId == recipeId);

    private async Task<RecipeResponse> LoadAsync(Guid id)
    {
        var r = await db.Recipes.AsNoTracking()
            .Include(x => x.Product).Include(x => x.CreatedBy)
            .Include(x => x.Items).ThenInclude(i => i.Ingredient).ThenInclude(i => i.BaseUnit)
            .Include(x => x.Items).ThenInclude(i => i.Unit)
            .SingleAsync(x => x.Id == id);
        var items = r.Items.OrderBy(i => i.LineNumber).ToList();
        var cost = RecipeCosting.Calculate(items.Select(i => new RecipeCosting.Line(i.BaseQuantity, RecipeCosting.UnitCostOf(i.Ingredient))).ToList(),
            r.YieldPieces, r.Product.CurrentPrice, r.Product.WholesalePrice);
        return new RecipeResponse(r.Id, r.ProductId, r.Product.Name, r.Version, r.YieldPieces, r.Notes, r.RetiredAt is null,
            await IsUsedAsync(r.Id), r.CreatedAt, r.CreatedBy.Name, r.Product.CurrentPrice, r.Product.WholesalePrice,
            cost.BatchCost, cost.PieceCost, cost.IsComplete, cost.Margin, cost.WholesaleMargin,
            items.Select(i => new RecipeItemResponse(i.IngredientId, i.Ingredient.Name, i.Quantity, i.UnitId, i.Unit.Code,
                i.BaseQuantity, i.Ingredient.BaseUnit.Code, RecipeCosting.UnitCostOf(i.Ingredient),
                RecipeCosting.LineCost(new RecipeCosting.Line(i.BaseQuantity, RecipeCosting.UnitCostOf(i.Ingredient))), i.Ingredient.IsStockable)).ToList());
    }
}
