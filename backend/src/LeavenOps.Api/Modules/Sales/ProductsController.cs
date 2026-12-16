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
[Route("api/products")]
[Authorize]
public class ProductsController(AppDbContext db, BusinessClock clock) : ControllerBase
{
    // GET /api/products?categoryId=&active=
    [HttpGet]
    public async Task<IEnumerable<ProductResponse>> Index(Guid? categoryId, bool? active)
    {
        var query = db.Products.AsNoTracking().Include(p => p.Category).AsQueryable();
        if (categoryId is not null) query = query.Where(p => p.CategoryId == categoryId);
        if (active is not null) query = query.Where(p => p.IsActive == active);

        var products = await query
            .OrderBy(p => p.Category.SortOrder).ThenBy(p => p.SortOrder).ThenBy(p => p.NameKey)
            .ToListAsync();
        return products.Select(ProductResponse.From);
    }

    // POST /api/products
    [HttpPost]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<ProductResponse>> Store(CreateProductRequest request)
    {
        var (name, category) = await ValidateAsync(request.Name, request.CategoryId, request.SortOrder);
        var price = ProductPricing.Validate("price", PriceType.Retail, request.Price, ModelState);
        var wholesale = ProductPricing.Validate("wholesalePrice", PriceType.Wholesale, request.WholesalePrice, ModelState);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var key = NameKey.From(name);
        if (await db.Products.AnyAsync(p => p.NameKey == key)) return Conflict(new { error = "name_taken" });

        var sortOrder = request.SortOrder
            ?? (await db.Products.Where(p => p.CategoryId == category!.Id).MaxAsync(p => (int?)p.SortOrder) ?? 0) + 1;
        var product = new Product { Name = name, NameKey = key, CategoryId = category!.Id, Category = category, SortOrder = sortOrder };
        var userId = AuthClaims.GetUserId(User)!.Value;
        ProductPricing.Set(db, product, PriceType.Retail, price, userId, clock.UtcNow);
        if (wholesale is not null) ProductPricing.Set(db, product, PriceType.Wholesale, wholesale, userId, clock.UtcNow);
        db.Products.Add(product);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }

        return Created($"/api/products/{product.Id}", ProductResponse.From(product));
    }

    // PUT /api/products/{id}
    // Name, category and order only: prices change through POST /api/products/{id}/price.
    [HttpPut("{id:guid}")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<ProductResponse>> Update(Guid id, UpdateProductRequest request)
    {
        var product = await db.Products.Include(p => p.Category).SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound();

        var (name, category) = await ValidateAsync(request.Name, request.CategoryId, request.SortOrder);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var key = NameKey.From(name);
        if (await db.Products.AnyAsync(p => p.NameKey == key && p.Id != id)) return Conflict(new { error = "name_taken" });

        product.Name = name;
        product.NameKey = key;
        product.CategoryId = category!.Id;
        product.Category = category;
        product.SortOrder = request.SortOrder ?? product.SortOrder;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }

        return ProductResponse.From(product);
    }

    // PATCH /api/products/{id}/active
    [HttpPatch("{id:guid}/active")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<ProductResponse>> SetActive(Guid id, Catalog.SetActiveRequest request)
    {
        if (request.IsActive is null)
        {
            ModelState.AddModelError("isActive", "required");
            return ValidationProblem(ModelState);
        }

        var product = await db.Products.Include(p => p.Category).SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound();

        product.IsActive = request.IsActive.Value;
        await db.SaveChangesAsync();
        return ProductResponse.From(product);
    }

    // PATCH /api/products/{id}/stock-tracking
    // "Lleva existencia" (E5). Turning it off keeps the movements; turning it on again continues from them.
    [HttpPatch("{id:guid}/stock-tracking")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<ProductResponse>> SetStockTracking(Guid id, StockTrackingRequest request)
    {
        if (request.TracksStock is null)
        {
            ModelState.AddModelError("tracksStock", "required");
            return ValidationProblem(ModelState);
        }

        var product = await db.Products.Include(p => p.Category).SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound();

        // Only tracks_stock is written, so a sale updating current_stock at the same time is not overwritten.
        product.TracksStock = request.TracksStock.Value;
        await db.SaveChangesAsync();
        return ProductResponse.From(product);
    }

    // POST /api/products/{id}/price
    [HttpPost("{id:guid}/price")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<ProductResponse>> SetPrice(Guid id, SetPriceRequest request)
    {
        if (!PriceType.IsValid(request.Type)) ModelState.AddModelError("type", "invalid_type");
        var price = ProductPricing.Validate("price", request.Type, request.Price, ModelState);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var product = await db.Products.Include(p => p.Category).SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound();

        ProductPricing.Set(db, product, request.Type!, price, AuthClaims.GetUserId(User)!.Value, clock.UtcNow);
        await db.SaveChangesAsync();
        return ProductResponse.From(product);
    }

    // GET /api/products/{id}/price-history
    [HttpGet("{id:guid}/price-history")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ActionResult<List<PriceHistoryEntry>>> PriceHistory(Guid id)
    {
        if (!await db.Products.AnyAsync(p => p.Id == id)) return NotFound();

        return await db.ProductPrices.AsNoTracking()
            .Where(p => p.ProductId == id)
            .OrderByDescending(p => p.EffectiveFrom).ThenByDescending(p => p.Id)
            .Select(p => new PriceHistoryEntry(p.PriceType, p.Price, p.EffectiveFrom, p.CreatedBy.Name))
            .ToListAsync();
    }

    private async Task<(string Name, ProductCategory? Category)> ValidateAsync(string? rawName, Guid? categoryId, int? sortOrder)
    {
        var name = NameKey.Clean(rawName);
        if (name.Length == 0) ModelState.AddModelError("name", "required");
        else if (name.Length > Product.NameMaxLength) ModelState.AddModelError("name", "too_long");

        if (sortOrder is < 0) ModelState.AddModelError("sortOrder", "must_not_be_negative");

        ProductCategory? category = null;
        if (categoryId is null) ModelState.AddModelError("categoryId", "required");
        else
        {
            category = await db.ProductCategories.SingleOrDefaultAsync(c => c.Id == categoryId);
            if (category is null) ModelState.AddModelError("categoryId", "not_found");
            else if (!category.IsActive) ModelState.AddModelError("categoryId", "inactive");
        }

        return (name, category);
    }
}
