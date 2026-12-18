using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Purchasing;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Inventory;

[ApiController]
[Route("api/inventory")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class InventoryController(AppDbContext db, InventoryLedger ledger, StockCounter counter, BusinessClock clock) : ControllerBase
{
    public const decimal MaxQuantity = 100_000m;

    // GET /api/inventory
    // Stockable ingredients (active, or inactive that still have stock) with stock, average cost and alerts.
    [HttpGet]
    public async Task<InventoryResponse> Index()
    {
        var opening = await ledger.OpeningDateAsync();
        var ingredients = await db.Ingredients.AsNoTracking().Include(i => i.BaseUnit)
            .Where(i => i.IsStockable && (i.IsActive || i.CurrentStock != 0))
            .OrderBy(i => i.NameKey)
            .ToListAsync();

        var items = ingredients.Select(i =>
        {
            var value = i.CurrentStock > 0 && i.AverageCost is not null
                ? Math.Round(i.CurrentStock * i.AverageCost.Value, 2, MidpointRounding.AwayFromZero)
                : 0m;
            return new StockItemResponse(i.Id, i.Name, i.Category, i.BaseUnit.Code, i.IsActive, i.CurrentStock, i.AverageCost, value,
                i.MinStock, opening is not null && i.MinStock is not null && i.CurrentStock < i.MinStock, i.CurrentStock < 0,
                i.AverageCost is not null);
        }).ToList();

        return new InventoryResponse(opening is not null, opening, items.Sum(i => i.StockValue), items);
    }

    // GET /api/inventory/{ingredientId}/movements
    [HttpGet("{ingredientId:guid}/movements")]
    public async Task<ActionResult<List<MovementResponse>>> Movements(Guid ingredientId)
    {
        if (!await db.Ingredients.AnyAsync(i => i.Id == ingredientId)) return NotFound();

        var movements = await db.InventoryMovements.AsNoTracking()
            .Where(m => m.IngredientId == ingredientId)
            .OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
            .Select(m => new
            {
                Movement = m,
                CreatedByName = m.CreatedBy.Name,
                IsReversed = db.InventoryMovements.Any(r => r.ReversesId == m.Id),
            })
            .ToListAsync();

        var purchaseItemIds = movements.Where(m => m.Movement.SourceType == MovementSource.PurchaseItem && m.Movement.SourceId != null)
            .Select(m => m.Movement.SourceId!.Value).ToList();
        var folios = await db.PurchaseItems.AsNoTracking().Where(i => purchaseItemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Purchase.Number }).ToDictionaryAsync(i => i.Id, i => Purchase.FormatFolio(i.Number));

        // Recipe exits point to the production that took them: "Concha ×40".
        var productionIds = movements.Where(m => m.Movement.SourceType == MovementSource.ProductMovement && m.Movement.SourceId != null)
            .Select(m => m.Movement.SourceId!.Value).ToList();
        var productions = await db.ProductMovements.AsNoTracking().Where(m => productionIds.Contains(m.Id))
            .Select(m => new { m.Id, m.Product.Name, m.Quantity }).ToDictionaryAsync(m => m.Id, m => $"{m.Name} ×{m.Quantity}");

        return movements.Select(x =>
        {
            var m = x.Movement;
            var reference = m.SourceId is null ? null
                : folios.TryGetValue(m.SourceId.Value, out var folio) ? folio
                : productions.GetValueOrDefault(m.SourceId.Value);
            return new MovementResponse(m.Id, m.OccurredOn, m.Type, m.Quantity, m.UnitCost, m.TotalCost, m.SourceType, m.SourceId,
                reference, m.ReversesId, x.IsReversed, m.Reason, x.CreatedByName, m.CreatedAt);
        }).ToList();
    }

    // POST /api/inventory/movements
    // Waste (quantity > 0, recorded as an exit) or a signed adjustment, always with a reason.
    [HttpPost("movements")]
    public async Task<ActionResult<MovementResponse>> RecordManual(ManualMovementRequest request)
    {
        if (request.Type is not (MovementType.Waste or MovementType.Adjustment)) ModelState.AddModelError("type", "invalid_type");

        var quantity = request.Quantity is null ? (decimal?)null : Math.Round(request.Quantity.Value, 6, MidpointRounding.AwayFromZero);
        if (quantity is null) ModelState.AddModelError("quantity", "required");
        else if (request.Type == MovementType.Waste && quantity <= 0) ModelState.AddModelError("quantity", "must_be_positive");
        else if (quantity == 0) ModelState.AddModelError("quantity", "must_not_be_zero");
        else if (Math.Abs(quantity.Value) > MaxQuantity) ModelState.AddModelError("quantity", "too_large");

        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length == 0) ModelState.AddModelError("reason", "required");
        else if (reason.Length > InventoryMovement.ReasonMaxLength) ModelState.AddModelError("reason", "too_long");

        var occurredOn = request.OccurredOn ?? clock.Today;
        if (occurredOn > clock.Today) ModelState.AddModelError("occurredOn", "future_date");

        if (request.IngredientId is null) ModelState.AddModelError("ingredientId", "required");
        else
        {
            var target = await db.Ingredients.AsNoTracking().SingleOrDefaultAsync(i => i.Id == request.IngredientId);
            if (target is null) ModelState.AddModelError("ingredientId", "not_found");
            else if (!target.IsStockable) ModelState.AddModelError("ingredientId", "not_stockable");
        }
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var opening = await ledger.OpeningDateAsync();
        if (opening is null) return Conflict(new { error = "opening_required" });
        if (occurredOn < opening)
        {
            ModelState.AddModelError("occurredOn", "before_opening");
            return ValidationProblem(ModelState);
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        var ingredient = (await ledger.LockAsync([request.IngredientId!.Value]))[request.IngredientId.Value];
        var signed = request.Type == MovementType.Waste ? -quantity!.Value : quantity!.Value;
        var movement = ledger.Record(ingredient, new InventoryLedger.Entry(request.Type!, signed, null, occurredOn,
            MovementSource.Manual, null, AuthClaims.GetUserId(User)!.Value, reason));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Created($"/api/inventory/{ingredient.Id}/movements", await LoadMovementAsync(movement.Id));
    }

    // POST /api/inventory/movements/{id}/reverse
    // Only manual movements (waste, adjustments) are reversed here: purchases are reversed by
    // cancelling them, and counts by counting again.
    [HttpPost("movements/{id:guid}/reverse")]
    public async Task<ActionResult<MovementResponse>> Reverse(Guid id, ReverseMovementRequest request)
    {
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length == 0) ModelState.AddModelError("reason", "required");
        else if (reason.Length > InventoryMovement.ReasonMaxLength) ModelState.AddModelError("reason", "too_long");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var original = await db.InventoryMovements.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id);
        if (original is null) return NotFound();
        if (original.SourceType != MovementSource.Manual || original.Type == MovementType.Reversal)
        {
            return Conflict(new { error = "not_reversible" });
        }

        var ingredient = (await ledger.LockAsync([original.IngredientId]))[original.IngredientId];
        if (await db.InventoryMovements.AnyAsync(m => m.ReversesId == id)) return Conflict(new { error = "already_reversed" });

        var reversal = ledger.Reverse(ingredient, original, AuthClaims.GetUserId(User)!.Value, reason);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "already_reversed" });
        }
        await transaction.CommitAsync();

        return Created($"/api/inventory/{ingredient.Id}/movements", await LoadMovementAsync(reversal.Id));
    }

    // GET /api/inventory/counts
    [HttpGet("counts")]
    public async Task<List<StockCountSummaryResponse>> Counts() =>
        await db.StockCounts.AsNoTracking()
            .OrderByDescending(c => c.CountedOn).ThenByDescending(c => c.CreatedAt)
            .Select(c => new StockCountSummaryResponse(c.Id, c.CountedOn, c.Type, c.Items.Count, c.CreatedBy.Name, c.CreatedAt))
            .ToListAsync();

    // GET /api/inventory/counts/{id}
    [HttpGet("counts/{id:guid}")]
    public async Task<ActionResult<StockCountResponse>> ShowCount(Guid id)
    {
        var count = await LoadCountAsync(id);
        return count is null ? NotFound() : count;
    }

    // POST /api/inventory/counts
    [HttpPost("counts")]
    public async Task<ActionResult<StockCountResponse>> RecordCount(RecordCountRequest request)
    {
        var outcome = await counter.RecordAsync(request, AuthClaims.GetUserId(User)!.Value, ModelState);
        return outcome switch
        {
            StockCounter.Saved saved => Created($"/api/inventory/counts/{saved.Count.Id}", await LoadCountAsync(saved.Count.Id)),
            StockCounter.Rejected rejected => Conflict(new { error = rejected.Error }),
            _ => ValidationProblem(ModelState),
        };
    }

    // GET /api/inventory/verify
    // Recomputes stock from the movements and reports any ingredient whose stored copy differs.
    [HttpGet("verify")]
    public async Task<VerifyResponse> Verify()
    {
        var sums = await db.InventoryMovements.AsNoTracking().GroupBy(m => m.IngredientId)
            .Select(g => new { IngredientId = g.Key, Stock = g.Sum(m => m.Quantity) })
            .ToDictionaryAsync(g => g.IngredientId, g => g.Stock);
        var stored = await db.Ingredients.AsNoTracking().Select(i => new { i.Id, i.Name, i.CurrentStock }).ToListAsync();

        var mismatches = stored
            .Select(i => new StockMismatch(i.Id, i.Name, i.CurrentStock, sums.GetValueOrDefault(i.Id)))
            .Where(m => m.StoredStock != m.MovementsStock)
            .ToList();
        return new VerifyResponse(mismatches.Count == 0, mismatches);
    }

    private async Task<MovementResponse> LoadMovementAsync(Guid id)
    {
        var m = await db.InventoryMovements.AsNoTracking().Include(x => x.CreatedBy).SingleAsync(x => x.Id == id);
        var isReversed = await db.InventoryMovements.AnyAsync(r => r.ReversesId == id);
        return new MovementResponse(m.Id, m.OccurredOn, m.Type, m.Quantity, m.UnitCost, m.TotalCost, m.SourceType, m.SourceId, null,
            m.ReversesId, isReversed, m.Reason, m.CreatedBy.Name, m.CreatedAt);
    }

    private async Task<StockCountResponse?> LoadCountAsync(Guid id)
    {
        var count = await db.StockCounts.AsNoTracking()
            .Include(c => c.CreatedBy)
            .Include(c => c.Items).ThenInclude(i => i.Ingredient).ThenInclude(i => i.BaseUnit)
            .SingleOrDefaultAsync(c => c.Id == id);
        if (count is null) return null;

        return new StockCountResponse(count.Id, count.CountedOn, count.Type, count.Notes, count.CreatedBy.Name, count.CreatedAt,
            count.Items.OrderBy(i => i.Ingredient.NameKey).Select(i => new StockCountItemResponse(i.IngredientId, i.Ingredient.Name,
                i.Ingredient.BaseUnit.Code, i.ExpectedQuantity, i.CountedQuantity, i.Difference, i.UnitCost)).ToList());
    }
}
