using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Sales;

// Reading is open to every signed-in user (the cashier sells from these); changes are admin-only.
[ApiController]
[Route("api/product-categories")]
[Authorize]
public class ProductCategoriesController(AppDbContext db, BusinessClock clock) : ControllerBase
{
    // GET /api/product-categories?active=
    [HttpGet]
    public async Task<IEnumerable<CategoryResponse>> Index(bool? active)
    {
        var query = db.ProductCategories.AsNoTracking();
        if (active is not null) query = query.Where(c => c.IsActive == active);
        var categories = await query.OrderBy(c => c.SortOrder).ThenBy(c => c.NameKey).ToListAsync();
        return categories.Select(CategoryResponse.From);
    }

    // POST /api/product-categories
    [HttpPost]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<CategoryResponse>> Store(CategoryRequest request)
    {
        var name = Validate(request);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var key = NameKey.From(name);
        if (await db.ProductCategories.AnyAsync(c => c.NameKey == key)) return Conflict(new { error = "name_taken" });

        var sortOrder = request.SortOrder ?? (await db.ProductCategories.MaxAsync(c => (int?)c.SortOrder) ?? 0) + 1;
        var category = new ProductCategory { Name = name, NameKey = key, SortOrder = sortOrder };
        db.ProductCategories.Add(category);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }

        return Created($"/api/product-categories/{category.Id}", CategoryResponse.From(category));
    }

    // PUT /api/product-categories/{id}
    [HttpPut("{id:guid}")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<CategoryResponse>> Update(Guid id, CategoryRequest request)
    {
        var category = await db.ProductCategories.SingleOrDefaultAsync(c => c.Id == id);
        if (category is null) return NotFound();

        var name = Validate(request);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var key = NameKey.From(name);
        if (await db.ProductCategories.AnyAsync(c => c.NameKey == key && c.Id != id)) return Conflict(new { error = "name_taken" });

        category.Name = name;
        category.NameKey = key;
        category.SortOrder = request.SortOrder ?? category.SortOrder;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }

        return CategoryResponse.From(category);
    }

    // PATCH /api/product-categories/{id}/active
    [HttpPatch("{id:guid}/active")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<CategoryResponse>> SetActive(Guid id, Catalog.SetActiveRequest request)
    {
        if (request.IsActive is null)
        {
            ModelState.AddModelError("isActive", "required");
            return ValidationProblem(ModelState);
        }

        var category = await db.ProductCategories.SingleOrDefaultAsync(c => c.Id == id);
        if (category is null) return NotFound();

        category.IsActive = request.IsActive.Value;
        await db.SaveChangesAsync();
        return CategoryResponse.From(category);
    }

    // POST /api/product-categories/{id}/price
    // Sets the same regular or wholesale price on every active product of the category, each with its history row.
    [HttpPost("{id:guid}/price")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<CategoryPriceResponse>> SetPrice(Guid id, SetPriceRequest request)
    {
        if (!PriceType.IsValid(request.Type)) ModelState.AddModelError("type", "invalid_type");
        var price = ProductPricing.Validate("price", request.Type, request.Price, ModelState);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        if (!await db.ProductCategories.AnyAsync(c => c.Id == id)) return NotFound();

        var products = await db.Products.Where(p => p.CategoryId == id && p.IsActive).ToListAsync();
        var userId = AuthClaims.GetUserId(User)!.Value;
        foreach (var product in products)
        {
            ProductPricing.Set(db, product, request.Type!, price, userId, clock.UtcNow);
        }
        await db.SaveChangesAsync();

        return new CategoryPriceResponse(products.Count);
    }

    private string Validate(CategoryRequest request)
    {
        var name = NameKey.Clean(request.Name);
        if (name.Length == 0) ModelState.AddModelError("name", "required");
        else if (name.Length > ProductCategory.NameMaxLength) ModelState.AddModelError("name", "too_long");
        if (request.SortOrder is < 0) ModelState.AddModelError("sortOrder", "must_not_be_negative");
        return name;
    }
}
