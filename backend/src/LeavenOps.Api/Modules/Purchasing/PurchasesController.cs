using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LeavenOps.Api.Modules.Purchasing;

[ApiController]
[Route("api/purchases")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class PurchasesController(AppDbContext db, PurchasePreparer preparer) : ControllerBase
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    // GET /api/purchases?from=&to=&supplierId=&ingredientId=&status=&page=&pageSize=
    [HttpGet]
    public async Task<PurchaseListResponse> Index(
        DateOnly? from, DateOnly? to, Guid? supplierId, Guid? ingredientId, string? status, int page = 1, int pageSize = DefaultPageSize)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = db.Purchases.AsNoTracking();
        if (from is not null) query = query.Where(p => p.PurchasedOn >= from);
        if (to is not null) query = query.Where(p => p.PurchasedOn <= to);
        if (supplierId is not null) query = query.Where(p => p.SupplierId == supplierId);
        if (ingredientId is not null) query = query.Where(p => p.Items.Any(i => i.IngredientId == ingredientId));
        if (!string.IsNullOrEmpty(status)) query = query.Where(p => p.Status == status);

        var totalCount = await query.CountAsync();
        var periodTotal = await query.Where(p => p.Status == PurchaseStatus.Confirmed).SumAsync(p => (decimal?)p.Total) ?? 0m;
        var rows = await query
            .OrderByDescending(p => p.PurchasedOn).ThenByDescending(p => p.Number)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new
            {
                p.Id, p.Number, p.PurchasedOn, p.SupplierId, SupplierName = p.Supplier.Name, p.PaymentMethod, p.Total, p.Status,
                ItemCount = p.Items.Count,
            })
            .ToListAsync();

        var items = rows.Select(p => new PurchaseSummaryResponse(p.Id, p.Number, Purchase.FormatFolio(p.Number), p.PurchasedOn,
            p.SupplierId, p.SupplierName, p.PaymentMethod, p.Total, p.Status, p.ItemCount)).ToList();
        return new PurchaseListResponse(items, page, pageSize, totalCount, periodTotal);
    }

    // GET /api/purchases/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PurchaseResponse>> Show(Guid id)
    {
        var purchase = await LoadAsync(id);
        return purchase is null ? NotFound() : PurchaseResponse.From(purchase);
    }

    // POST /api/purchases
    // Idempotent: sending the same idempotency key twice returns the purchase saved the first time.
    [HttpPost]
    public async Task<ActionResult<PurchaseResponse>> Store(RecordPurchaseRequest request)
    {
        if (request.IdempotencyKey is null || request.IdempotencyKey == Guid.Empty)
        {
            ModelState.AddModelError("idempotencyKey", "required");
        }
        else if (await FindByKeyAsync(request.IdempotencyKey.Value) is { } existing)
        {
            return Ok(PurchaseResponse.From(existing));
        }

        var prepared = await preparer.PrepareAsync(request, ModelState);
        if (!ModelState.IsValid || prepared is null) return ValidationProblem(ModelState);

        var purchase = new Purchase
        {
            PurchasedOn = prepared.PurchasedOn,
            SupplierId = prepared.Supplier.Id,
            PaymentMethod = prepared.PaymentMethod,
            Notes = prepared.Notes,
            Total = prepared.Total,
            CreatedById = AuthClaims.GetUserId(User)!.Value,
            IdempotencyKey = request.IdempotencyKey!.Value,
            Items = prepared.Lines.Select(l => new PurchaseItem
            {
                LineNumber = l.LineNumber,
                IngredientId = l.Ingredient.Id,
                PackageId = l.PackageId,
                Brand = l.Brand,
                PackageName = l.PackageName,
                PackageSize = l.PackageSize,
                UnitId = l.Unit.Id,
                IsBulk = l.IsBulk,
                PackageCount = l.PackageCount,
                Amount = l.Calculation.Amount,
                BaseQuantity = l.Calculation.BaseQuantity,
                UnitCost = l.Calculation.UnitCost,
                PackagePrice = l.Calculation.PackagePrice,
            }).ToList(),
        };

        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            db.Purchases.Add(purchase);
            await db.SaveChangesAsync();
            await IngredientCostUpdater.RefreshAsync(db, prepared.Lines.Select(l => l.Ingredient.Id));
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
                                           && pg.ConstraintName == "ix_purchases_idempotency_key")
        {
            // A concurrent request with the same key won the race; answer with its purchase.
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            return Ok(PurchaseResponse.From((await FindByKeyAsync(request.IdempotencyKey!.Value))!));
        }

        db.ChangeTracker.Clear();
        return Created($"/api/purchases/{purchase.Id}", PurchaseResponse.From((await LoadAsync(purchase.Id))!));
    }

    private Task<Purchase?> FindByKeyAsync(Guid key) => Detailed().SingleOrDefaultAsync(p => p.IdempotencyKey == key);

    private Task<Purchase?> LoadAsync(Guid id) => Detailed().SingleOrDefaultAsync(p => p.Id == id);

    private IQueryable<Purchase> Detailed() => db.Purchases.AsNoTracking()
        .Include(p => p.Supplier)
        .Include(p => p.CreatedBy)
        .Include(p => p.CancelledBy)
        .Include(p => p.Items).ThenInclude(i => i.Ingredient).ThenInclude(i => i.BaseUnit)
        .Include(p => p.Items).ThenInclude(i => i.Unit)
        .AsSplitQuery();
}
