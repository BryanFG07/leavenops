using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Recipes;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Production;

// Both roles record production and waste (P2). The cashier only reverses what they recorded today (P3).
[ApiController]
[Authorize]
public class ProductionController(AppDbContext db, BusinessClock clock, ProductStockLedger ledger, RecipeConsumption recipes) : ControllerBase
{
    public const int MaxLines = 100;
    public const int MaxQuantity = 9_999;

    // GET /api/product-stock?date=
    // Products that track stock (active, or inactive with pieces left), with the day's produced, sold
    // and waste, and the stock left at the end of that day.
    [HttpGet("/api/product-stock")]
    public async Task<ProductStockDayResponse> Stock(DateOnly? date)
    {
        var day = date ?? clock.Today;
        var products = await db.Products.AsNoTracking().Include(p => p.Category)
            .Where(p => p.TracksStock && (p.IsActive || p.CurrentStock != 0))
            .OrderBy(p => p.Category.SortOrder).ThenBy(p => p.SortOrder).ThenBy(p => p.NameKey)
            .ToListAsync();
        var ids = products.Select(p => p.Id).ToList();

        var available = await db.ProductMovements.AsNoTracking()
            .Where(m => ids.Contains(m.ProductId) && m.BusinessDate <= day)
            .GroupBy(m => m.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(m => m.Quantity) })
            .ToDictionaryAsync(g => g.ProductId, g => g.Quantity);

        // A reversal counts against the kind of movement it undoes.
        var ofDay = await db.ProductMovements.AsNoTracking()
            .Where(m => ids.Contains(m.ProductId) && m.BusinessDate == day)
            .Select(m => new
            {
                m.ProductId,
                m.Quantity,
                Kind = m.Type == ProductMovementType.Reversal
                    ? db.ProductMovements.Where(o => o.Id == m.ReversesId).Select(o => o.Type).First()
                    : m.Type,
            })
            .ToListAsync();

        int Sum(Guid id, params string[] kinds) => ofDay.Where(m => m.ProductId == id && kinds.Contains(m.Kind)).Sum(m => m.Quantity);

        return new ProductStockDayResponse(day, products.Select(p => new ProductStockResponse(
            p.Id, p.Name, p.Category.Name, p.IsActive, p.CurrentPrice,
            Produced: Sum(p.Id, ProductMovementType.Production),
            Sold: -Sum(p.Id, ProductMovementType.Sale, ProductMovementType.SaleCancel),
            Waste: -Sum(p.Id, ProductMovementType.Waste),
            Available: available.GetValueOrDefault(p.Id))).ToList());
    }

    // GET /api/product-stock/verify
    // Recomputes the stock from the movements and reports any product whose stored copy differs.
    [HttpGet("/api/product-stock/verify")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public async Task<ProductStockVerifyResponse> Verify()
    {
        var sums = await db.ProductMovements.AsNoTracking().GroupBy(m => m.ProductId)
            .Select(g => new { ProductId = g.Key, Stock = g.Sum(m => m.Quantity) })
            .ToDictionaryAsync(g => g.ProductId, g => g.Stock);
        var stored = await db.Products.AsNoTracking().Select(p => new { p.Id, p.Name, p.CurrentStock }).ToListAsync();
        var mismatches = stored
            .Select(p => new ProductStockMismatch(p.Id, p.Name, p.CurrentStock, sums.GetValueOrDefault(p.Id)))
            .Where(m => m.StoredStock != m.MovementsStock)
            .ToList();
        return new ProductStockVerifyResponse(mismatches.Count == 0, mismatches);
    }

    // GET /api/product-movements?date=
    [HttpGet("/api/product-movements")]
    public async Task<List<ProductMovementResponse>> Movements(DateOnly? date)
    {
        var day = date ?? clock.Today;
        return await LoadAsync(db.ProductMovements.Where(m => m.BusinessDate == day));
    }

    // POST /api/product-movements/production
    // The day's production: pieces per product, always dated today. Idempotent by key.
    [HttpPost("/api/product-movements/production")]
    public async Task<ActionResult<List<ProductMovementResponse>>> Production(RecordProductionRequest request)
    {
        if (request.IdempotencyKey is not { } key || key == Guid.Empty)
        {
            ModelState.AddModelError("idempotencyKey", "required");
            return ValidationProblem(ModelState);
        }
        if (await AnyWithKeyAsync(key, ProductMovementType.Production)) return Ok(await LoadByKeyAsync(key));
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var items = request.Items;
        if (items is null || items.Count == 0) ModelState.AddModelError("items", "required");
        else if (items.Count > MaxLines) ModelState.AddModelError("items", "too_many");
        else
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i].ProductId is null) ModelState.AddModelError($"items[{i}].productId", "required");
                else if (items.Take(i).Any(o => o.ProductId == items[i].ProductId)) ModelState.AddModelError($"items[{i}].productId", "duplicate");
                ValidateQuantity($"items[{i}].quantity", items[i].Quantity);
            }
        }
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var products = await ledger.LockAsync(items!.Select(i => i.ProductId!.Value));
        for (var i = 0; i < items!.Count; i++)
        {
            if (!products.TryGetValue(items[i].ProductId!.Value, out var product)) ModelState.AddModelError($"items[{i}].productId", "not_found");
            else if (!product.TracksStock) ModelState.AddModelError($"items[{i}].productId", "not_tracked");
            else if (!product.IsActive) ModelState.AddModelError($"items[{i}].productId", "inactive");
        }
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var current = await recipes.CurrentRecipesAsync(products.Keys);
        var planned = new List<RecipeConsumption.Planned>();
        foreach (var item in items)
        {
            var movement = ledger.Record(products[item.ProductId!.Value], ProductMovementType.Production, item.Quantity!.Value, UserId,
                idempotencyKey: key);
            if (current.TryGetValue(movement.ProductId, out var recipe)) planned.Add(new(movement, recipe));
        }
        var shortIngredients = await recipes.ConsumeAsync(planned, clock.Today, UserId);
        var result = await SaveAsync(transaction, key);
        if (shortIngredients.Count > 0 && result.Result is CreatedResult { Value: List<ProductMovementResponse> saved })
        {
            return Created("/api/product-movements", saved.Select(m => m with { ShortIngredients = shortIngredients }).ToList());
        }
        return result;
    }

    // POST /api/product-movements/waste
    // Pieces lost, with a reason (P4) and the sale price in effect as a reference.
    [HttpPost("/api/product-movements/waste")]
    public async Task<ActionResult<List<ProductMovementResponse>>> Waste(RecordWasteRequest request)
    {
        if (request.IdempotencyKey is not { } key || key == Guid.Empty)
        {
            ModelState.AddModelError("idempotencyKey", "required");
            return ValidationProblem(ModelState);
        }
        if (await AnyWithKeyAsync(key, ProductMovementType.Waste)) return Ok(await LoadByKeyAsync(key));
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        if (request.ProductId is null) ModelState.AddModelError("productId", "required");
        ValidateQuantity("quantity", request.Quantity);
        if (string.IsNullOrWhiteSpace(request.Reason)) ModelState.AddModelError("reason", "required");
        else if (!WasteReason.IsValid(request.Reason)) ModelState.AddModelError("reason", "invalid_reason");
        var notes = CleanNotes(request.Notes);
        if (request.Reason == WasteReason.Other && notes is null) ModelState.AddModelError("notes", "required");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var products = await ledger.LockAsync([request.ProductId!.Value]);
        if (!products.TryGetValue(request.ProductId.Value, out var product)) ModelState.AddModelError("productId", "not_found");
        else if (!product.TracksStock) ModelState.AddModelError("productId", "not_tracked");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        ledger.Record(product!, ProductMovementType.Waste, -request.Quantity!.Value, UserId,
            wasteReason: request.Reason, notes: notes, unitPrice: product!.CurrentPrice, idempotencyKey: key);
        return await SaveAsync(transaction, key);
    }

    // POST /api/product-movements/{id}/reverse
    // Undoes a production or waste once. The cashier only reverses their own entries of today (P3).
    [HttpPost("/api/product-movements/{id:guid}/reverse")]
    public async Task<ActionResult<ProductMovementResponse>> Reverse(Guid id, ReverseProductMovementRequest request)
    {
        var notes = CleanNotes(request.Notes);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var original = await db.ProductMovements.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id);
        if (original is null) return NotFound();
        if (!ProductMovementType.IsReversible(original.Type)) return Conflict(new { error = "not_reversible" });
        if (!IsAdmin && (original.CreatedById != UserId || original.BusinessDate != clock.Today)) return Forbid();

        var product = (await ledger.LockAsync([original.ProductId]))[original.ProductId];
        if (await db.ProductMovements.AnyAsync(m => m.ReversesId == id)) return Conflict(new { error = "already_reversed" });

        var reversal = ledger.Record(product, ProductMovementType.Reversal, -original.Quantity, UserId, notes: notes, reversesId: id);
        if (original.Type == ProductMovementType.Production)
        {
            await recipes.ReturnAsync(original.Id, UserId, $"Producción revertida: {product.Name}");
        }
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "already_reversed" });
        }
        await transaction.CommitAsync();

        db.ChangeTracker.Clear();
        return Created("/api/product-movements", (await LoadAsync(db.ProductMovements.Where(m => m.Id == reversal.Id))).Single());
    }

    private async Task<ActionResult<List<ProductMovementResponse>>> SaveAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction, Guid key)
    {
        try
        {
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("ix_product_movements_idempotency"))
        {
            // A concurrent request with the same key won the race; answer with what it saved.
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            return Ok(await LoadByKeyAsync(key));
        }

        db.ChangeTracker.Clear();
        return Created("/api/product-movements", await LoadByKeyAsync(key));
    }

    private void ValidateQuantity(string field, int? quantity)
    {
        if (quantity is not { } q) ModelState.AddModelError(field, "required");
        else if (q <= 0) ModelState.AddModelError(field, "must_be_positive");
        else if (q > MaxQuantity) ModelState.AddModelError(field, "too_large");
    }

    private string? CleanNotes(string? notes)
    {
        var text = notes?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length > ProductMovement.NotesMaxLength) ModelState.AddModelError("notes", "too_long");
        return text;
    }

    // A key is only replayed on the endpoint that used it; on the other one it is rejected.
    private async Task<bool> AnyWithKeyAsync(Guid key, string type)
    {
        var used = await db.ProductMovements.Where(m => m.IdempotencyKey == key).Select(m => m.Type).FirstOrDefaultAsync();
        if (used is not null && used != type) ModelState.AddModelError("idempotencyKey", "key_reused");
        return used == type;
    }

    private Task<List<ProductMovementResponse>> LoadByKeyAsync(Guid key) =>
        LoadAsync(db.ProductMovements.Where(m => m.IdempotencyKey == key));

    private async Task<List<ProductMovementResponse>> LoadAsync(IQueryable<ProductMovement> query) =>
        await query.AsNoTracking()
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Select(m => new ProductMovementResponse(
                m.Id, m.ProductId, m.Product.Name, m.BusinessDate, m.Type, m.Quantity, m.WasteReason, m.Notes, m.UnitPrice,
                m.SaleId, m.ReversesId, db.ProductMovements.Any(r => r.ReversesId == m.Id),
                m.CreatedById, m.CreatedBy.Name, m.CreatedAt,
                db.Recipes.Where(r => r.Id == m.RecipeId).Select(r => (int?)r.Version).FirstOrDefault(),
                IsAdmin ? m.IngredientsCost : null))
            .ToListAsync();

    private bool IsAdmin => User.IsInRole(UserRole.Admin);

    private Guid UserId => AuthClaims.GetUserId(User)!.Value;
}
