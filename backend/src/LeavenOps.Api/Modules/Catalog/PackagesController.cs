using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Catalog;

[ApiController]
[Route("api/packages")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class PackagesController(AppDbContext db) : ControllerBase
{
    // GET /api/packages?ingredientId=&active=
    [HttpGet]
    public async Task<IEnumerable<PackageResponse>> Index(Guid? ingredientId, bool? active)
    {
        var query = db.Packages.AsNoTracking().Include(p => p.Unit).AsQueryable();
        if (ingredientId is not null) query = query.Where(p => p.IngredientId == ingredientId);
        if (active is not null) query = query.Where(p => p.IsActive == active);

        var packages = await query.OrderBy(p => p.Name).ThenBy(p => p.Size).ThenBy(p => p.Brand).ToListAsync();
        return packages.Select(PackageResponse.From);
    }

    // POST /api/packages
    [HttpPost]
    public async Task<ActionResult<PackageResponse>> Store(PackageRequest request)
    {
        Ingredient? ingredient = null;
        if (request.IngredientId is null) ModelState.AddModelError("ingredientId", "required");
        else
        {
            ingredient = await db.Ingredients.Include(i => i.BaseUnit).SingleOrDefaultAsync(i => i.Id == request.IngredientId);
            if (ingredient is null) ModelState.AddModelError("ingredientId", "not_found");
        }

        var unit = await ValidateAsync(request, ingredient);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var package = new Package
        {
            IngredientId = ingredient!.Id,
            Name = NameKey.Clean(request.Name),
            Brand = CleanBrand(request.Brand),
            Size = request.Size!.Value,
            UnitId = unit!.Id,
            Unit = unit,
            IsBulk = request.IsBulk ?? false,
        };
        db.Packages.Add(package);
        await db.SaveChangesAsync();

        return Created($"/api/packages/{package.Id}", PackageResponse.From(package));
    }

    // PUT /api/packages/{id}
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PackageResponse>> Update(Guid id, PackageRequest request)
    {
        var package = await db.Packages
            .Include(p => p.Unit)
            .Include(p => p.Ingredient).ThenInclude(i => i.BaseUnit)
            .SingleOrDefaultAsync(p => p.Id == id);
        if (package is null) return NotFound();

        var unit = await ValidateAsync(request, package.Ingredient);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        package.Name = NameKey.Clean(request.Name);
        package.Brand = CleanBrand(request.Brand);
        package.Size = request.Size!.Value;
        package.UnitId = unit!.Id;
        package.Unit = unit;
        package.IsBulk = request.IsBulk ?? package.IsBulk;
        await db.SaveChangesAsync();

        return PackageResponse.From(package);
    }

    // PATCH /api/packages/{id}/active
    [HttpPatch("{id:guid}/active")]
    public async Task<ActionResult<PackageResponse>> SetActive(Guid id, SetActiveRequest request)
    {
        if (request.IsActive is null)
        {
            ModelState.AddModelError("isActive", "required");
            return ValidationProblem(ModelState);
        }

        var package = await db.Packages.Include(p => p.Unit).SingleOrDefaultAsync(p => p.Id == id);
        if (package is null) return NotFound();

        package.IsActive = request.IsActive.Value;
        await db.SaveChangesAsync();
        return PackageResponse.From(package);
    }

    private async Task<Unit?> ValidateAsync(PackageRequest request, Ingredient? ingredient)
    {
        var name = NameKey.Clean(request.Name);
        if (name.Length == 0) ModelState.AddModelError("name", "required");
        else if (name.Length > Package.NameMaxLength) ModelState.AddModelError("name", "too_long");

        if (request.Brand?.Trim().Length > Package.BrandMaxLength) ModelState.AddModelError("brand", "too_long");

        if (request.Size is null) ModelState.AddModelError("size", "required");
        else if (request.Size <= 0) ModelState.AddModelError("size", "must_be_positive");

        Unit? unit = null;
        if (request.UnitId is null) ModelState.AddModelError("unitId", "required");
        else
        {
            unit = await db.Units.SingleOrDefaultAsync(u => u.Id == request.UnitId);
            if (unit is null) ModelState.AddModelError("unitId", "not_found");
            else if (ingredient is not null && unit.Dimension != ingredient.BaseUnit.Dimension)
            {
                ModelState.AddModelError("unitId", "incompatible_unit");
            }
        }

        return unit;
    }

    private static string? CleanBrand(string? brand) => string.IsNullOrWhiteSpace(brand) ? null : NameKey.Clean(brand);
}
