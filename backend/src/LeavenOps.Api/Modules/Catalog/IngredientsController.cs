using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Catalog;

[ApiController]
[Route("api/ingredients")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class IngredientsController(AppDbContext db) : ControllerBase
{
    // GET /api/ingredients?search=&category=&active=
    [HttpGet]
    public async Task<IEnumerable<IngredientResponse>> Index(string? search, string? category, bool? active)
    {
        var query = db.Ingredients.AsNoTracking().Include(i => i.BaseUnit).AsQueryable();

        var key = NameKey.From(search);
        if (key.Length > 0) query = query.Where(i => i.NameKey.Contains(key));
        if (!string.IsNullOrEmpty(category)) query = query.Where(i => i.Category == category);
        if (active is not null) query = query.Where(i => i.IsActive == active);

        var ingredients = await query.OrderBy(i => i.NameKey).ToListAsync();
        return ingredients.Select(IngredientResponse.From);
    }

    // GET /api/ingredients/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<IngredientResponse>> Show(Guid id)
    {
        var ingredient = await db.Ingredients.AsNoTracking().Include(i => i.BaseUnit).SingleOrDefaultAsync(i => i.Id == id);
        return ingredient is null ? NotFound() : IngredientResponse.From(ingredient);
    }

    // POST /api/ingredients
    [HttpPost]
    public async Task<ActionResult<IngredientResponse>> Store(IngredientRequest request)
    {
        var baseUnit = await ValidateAsync(request);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var name = NameKey.Clean(request.Name);
        var key = NameKey.From(name);
        if (await db.Ingredients.AnyAsync(i => i.NameKey == key)) return Conflict(new { error = "name_taken" });

        var ingredient = new Ingredient
        {
            Name = name,
            NameKey = key,
            Category = request.Category!,
            BaseUnitId = baseUnit!.Id,
            BaseUnit = baseUnit,
            IsStockable = request.IsStockable ?? true,
            MinStock = request.MinStock,
            Notes = CleanNotes(request.Notes),
        };
        db.Ingredients.Add(ingredient);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }

        return Created($"/api/ingredients/{ingredient.Id}", IngredientResponse.From(ingredient));
    }

    // PUT /api/ingredients/{id}
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<IngredientResponse>> Update(Guid id, IngredientRequest request)
    {
        // The row lock makes the stock check below see any production or purchase that moves it meanwhile.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM ingredients WHERE id = {id} FOR UPDATE");
        var ingredient = await db.Ingredients.Include(i => i.BaseUnit).SingleOrDefaultAsync(i => i.Id == id);
        if (ingredient is null) return NotFound();

        var baseUnit = await ValidateAsync(request);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var name = NameKey.Clean(request.Name);
        var key = NameKey.From(name);
        if (await db.Ingredients.AnyAsync(i => i.NameKey == key && i.Id != id)) return Conflict(new { error = "name_taken" });

        if (baseUnit!.Id != ingredient.BaseUnitId && await CatalogRules.IsBaseUnitLockedAsync(db, ingredient.Id))
        {
            return Conflict(new { error = "base_unit_locked" });
        }

        // Stock of a non-stockable ingredient could never be counted or adjusted back to zero.
        if (request.IsStockable == false && ingredient.IsStockable && ingredient.CurrentStock != 0)
        {
            return Conflict(new { error = "has_stock" });
        }

        ingredient.Name = name;
        ingredient.NameKey = key;
        ingredient.Category = request.Category!;
        ingredient.BaseUnitId = baseUnit.Id;
        ingredient.BaseUnit = baseUnit;
        ingredient.IsStockable = request.IsStockable ?? ingredient.IsStockable;
        ingredient.MinStock = request.MinStock;
        ingredient.Notes = CleanNotes(request.Notes);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }

        await transaction.CommitAsync();
        return IngredientResponse.From(ingredient);
    }

    // PATCH /api/ingredients/{id}/active
    [HttpPatch("{id:guid}/active")]
    public async Task<ActionResult<IngredientResponse>> SetActive(Guid id, SetActiveRequest request)
    {
        if (request.IsActive is null)
        {
            ModelState.AddModelError("isActive", "required");
            return ValidationProblem(ModelState);
        }

        var ingredient = await db.Ingredients.Include(i => i.BaseUnit).SingleOrDefaultAsync(i => i.Id == id);
        if (ingredient is null) return NotFound();

        ingredient.IsActive = request.IsActive.Value;
        await db.SaveChangesAsync();
        return IngredientResponse.From(ingredient);
    }

    private async Task<Unit?> ValidateAsync(IngredientRequest request)
    {
        var name = NameKey.Clean(request.Name);
        if (name.Length == 0) ModelState.AddModelError("name", "required");
        else if (name.Length > Ingredient.NameMaxLength) ModelState.AddModelError("name", "too_long");

        if (!IngredientCategory.IsValid(request.Category)) ModelState.AddModelError("category", "invalid_category");

        if (request.MinStock < 0) ModelState.AddModelError("minStock", "must_not_be_negative");

        if (request.Notes?.Trim().Length > Ingredient.NotesMaxLength) ModelState.AddModelError("notes", "too_long");

        Unit? baseUnit = null;
        if (request.BaseUnitId is null) ModelState.AddModelError("baseUnitId", "required");
        else
        {
            baseUnit = await db.Units.SingleOrDefaultAsync(u => u.Id == request.BaseUnitId);
            // An ingredient is measured in a base unit (kg, L or piece); g and ml are only for capture.
            if (baseUnit is null || !baseUnit.IsBase) ModelState.AddModelError("baseUnitId", "invalid_base_unit");
        }

        return baseUnit;
    }

    private static string? CleanNotes(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
}
