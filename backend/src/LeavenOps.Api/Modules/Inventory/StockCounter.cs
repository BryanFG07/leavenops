using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Purchasing;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Inventory;

// Records a physical count (already confirmed) and the movements it implies:
// - opening:  stock starts at what was counted, valued at the last known purchase cost;
//             purchases dated after the count that were captured earlier get their entries now.
// - periodic: the difference against current stock becomes count_consumption or count_surplus.
public class StockCounter(AppDbContext db, InventoryLedger ledger, PurchaseInventory purchases, BusinessClock clock,
    LeavenOps.Api.Modules.Recipes.RecipeConsumption recipes)
{
    public const decimal MaxQuantity = 100_000m;

    public abstract record Outcome;
    public sealed record Saved(StockCount Count) : Outcome;
    public sealed record Rejected(string Error) : Outcome;
    public sealed record Invalid : Outcome;

    public async Task<Outcome> RecordAsync(RecordCountRequest request, Guid userId, ModelStateDictionary errors)
    {
        if (request.IdempotencyKey is null || request.IdempotencyKey == Guid.Empty) errors.AddModelError("idempotencyKey", "required");
        if (!StockCountType.IsValid(request.Type)) errors.AddModelError("type", "invalid_type");

        var today = clock.Today;
        if (request.CountedOn is null) errors.AddModelError("countedOn", "required");
        else if (request.CountedOn > today) errors.AddModelError("countedOn", "future_date");

        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (notes?.Length > StockCount.NotesMaxLength) errors.AddModelError("notes", "too_long");

        var lines = request.Items ?? [];
        if (lines.Count == 0) errors.AddModelError("items", "required");

        var ingredientIds = lines.Where(l => l.IngredientId is not null).Select(l => l.IngredientId!.Value).ToList();
        var known = await db.Ingredients.AsNoTracking().Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
        var seen = new HashSet<Guid>();
        var counted = new List<(Guid IngredientId, decimal Quantity)>();
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var prefix = $"items[{index}]";
            if (line.IngredientId is null) errors.AddModelError($"{prefix}.ingredientId", "required");
            else if (!known.TryGetValue(line.IngredientId.Value, out var ingredient)) errors.AddModelError($"{prefix}.ingredientId", "not_found");
            else if (!ingredient.IsStockable) errors.AddModelError($"{prefix}.ingredientId", "not_stockable");
            else if (!seen.Add(ingredient.Id)) errors.AddModelError($"{prefix}.ingredientId", "duplicate");

            var quantity = line.CountedQuantity is null ? (decimal?)null : Math.Round(line.CountedQuantity.Value, 6, MidpointRounding.AwayFromZero);
            if (quantity is null) errors.AddModelError($"{prefix}.countedQuantity", "required");
            else if (quantity < 0) errors.AddModelError($"{prefix}.countedQuantity", "must_not_be_negative");
            else if (quantity > MaxQuantity) errors.AddModelError($"{prefix}.countedQuantity", "too_large");
            else if (line.IngredientId is not null) counted.Add((line.IngredientId.Value, quantity.Value));
        }

        if (!errors.IsValid) return new Invalid();

        if (await db.StockCounts.AnyAsync(c => c.IdempotencyKey == request.IdempotencyKey))
        {
            return new Saved(await db.StockCounts.SingleAsync(c => c.IdempotencyKey == request.IdempotencyKey));
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledger.LockOpeningAsync();

        var opening = await ledger.OpeningDateAsync();
        var isOpening = request.Type == StockCountType.Opening;
        if (isOpening && opening is not null) return new Rejected("opening_exists");
        if (!isOpening && opening is null) return new Rejected("opening_required");
        // Periodic counts are compared with the stock right now, so they are dated today: a backdated
        // count would book later purchases as consumption.
        if (!isOpening && request.CountedOn != today)
        {
            errors.AddModelError("countedOn", "must_be_today");
            return new Invalid();
        }

        try
        {
            var ingredients = await ledger.LockAsync(counted.Select(c => c.IngredientId));
            var openingCosts = isOpening
                ? await CostsOnOrBeforeAsync(request.CountedOn!.Value, ingredients.Keys)
                : new Dictionary<Guid, decimal?>();
            var count = new StockCount
            {
                Type = request.Type!,
                CountedOn = request.CountedOn!.Value,
                Notes = notes,
                IdempotencyKey = request.IdempotencyKey!.Value,
                CreatedById = userId,
                CreatedAt = clock.UtcNow,
            };

            foreach (var (ingredientId, quantity) in counted)
            {
                var ingredient = ingredients[ingredientId];
                var expected = isOpening ? 0m : ingredient.CurrentStock;
                var difference = quantity - expected;
                var item = new StockCountItem
                {
                    StockCountId = count.Id,
                    IngredientId = ingredientId,
                    ExpectedQuantity = expected,
                    CountedQuantity = quantity,
                    Difference = difference,
                    UnitCost = (isOpening ? openingCosts.GetValueOrDefault(ingredientId) : ingredient.AverageCost) ?? 0m,
                };
                count.Items.Add(item);

                if (difference != 0)
                {
                    RecordDifference(ingredient, item, isOpening ? openingCosts.GetValueOrDefault(ingredientId) : null,
                        isOpening, count.CountedOn, userId);
                }
            }

            db.StockCounts.Add(count);
            await db.SaveChangesAsync();

            if (isOpening)
            {
                await EnterLaterPurchasesAsync(count.CountedOn, userId);
                await recipes.ConsumeLaterProductionsAsync(count.CountedOn, userId);
            }

            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return new Saved(count);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("ix_stock_counts_single_opening"))
        {
            await transaction.RollbackAsync();
            return new Rejected("opening_exists");
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("ix_stock_counts_idempotency_key"))
        {
            // A concurrent retry of the same count won the race.
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            return new Saved(await db.StockCounts.SingleAsync(c => c.IdempotencyKey == request.IdempotencyKey));
        }
    }

    private void RecordDifference(Ingredient ingredient, StockCountItem item, decimal? openingCost, bool isOpening,
        DateOnly countedOn, Guid userId)
    {
        var (type, cost) = isOpening
            ? (MovementType.Opening, openingCost)
            : (item.Difference < 0 ? MovementType.CountConsumption : MovementType.CountSurplus, (decimal?)null);
        ledger.Record(ingredient, new InventoryLedger.Entry(type, item.Difference, cost, countedOn,
            MovementSource.StockCountItem, item.Id, userId));
    }

    // Opening cost: the latest confirmed purchase cost dated on or before the count, never a later one.
    private async Task<Dictionary<Guid, decimal?>> CostsOnOrBeforeAsync(DateOnly countedOn, IEnumerable<Guid> ingredientIds)
    {
        var ids = ingredientIds.ToList();
        var lines = await db.PurchaseItems.AsNoTracking()
            .Where(i => ids.Contains(i.IngredientId) && i.Purchase.Status == PurchaseStatus.Confirmed
                        && i.Purchase.PurchasedOn <= countedOn)
            .Select(i => new { i.IngredientId, i.UnitCost, i.Purchase.PurchasedOn, i.Purchase.Number, i.LineNumber })
            .ToListAsync();
        return lines.GroupBy(l => l.IngredientId).ToDictionary(g => g.Key,
            g => (decimal?)g.OrderByDescending(l => l.PurchasedOn).ThenByDescending(l => l.Number)
                .ThenByDescending(l => l.LineNumber).First().UnitCost);
    }

    // Purchases captured before the opening count but dated after it.
    private async Task EnterLaterPurchasesAsync(DateOnly countedOn, Guid userId)
    {
        var later = await db.Purchases
            .Where(p => p.Status == PurchaseStatus.Confirmed && p.PurchasedOn > countedOn)
            .OrderBy(p => p.PurchasedOn).ThenBy(p => p.Number)
            .Select(p => new { p.Id, p.PurchasedOn })
            .ToListAsync();

        foreach (var purchase in later)
        {
            var items = await db.PurchaseItems.Where(i => i.PurchaseId == purchase.Id).OrderBy(i => i.LineNumber).ToListAsync();
            await purchases.EnterAsync(items, purchase.PurchasedOn, userId);
        }
    }
}
