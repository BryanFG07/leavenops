using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Inventory;

// The only place that writes inventory movements. Callers lock the ingredients first (inside
// their transaction), then record; stock and average are updated on the same tracked rows,
// so the derived copies on ingredients always equal the sum of movements.
public class InventoryLedger(AppDbContext db, BusinessClock clock)
{
    public async Task<Dictionary<Guid, Ingredient>> LockAsync(IEnumerable<Guid> ingredientIds)
    {
        var ids = ingredientIds.Distinct().Order().ToArray();
        if (ids.Length == 0) return [];
        await db.Database.ExecuteSqlAsync($"SELECT id FROM ingredients WHERE id = ANY({ids}) ORDER BY id FOR UPDATE");
        var ingredients = await db.Ingredients.Where(i => ids.Contains(i.Id)).ToListAsync();
        // Rows this context already tracked may be older than the lock: re-read them (never
        // discarding pending changes, which callers save before locking).
        foreach (var ingredient in ingredients.Where(i => db.Entry(i).State == EntityState.Unchanged))
        {
            await db.Entry(ingredient).ReloadAsync();
        }
        return ingredients.ToDictionary(i => i.Id);
    }

    public record Entry(
        string Type,
        decimal Quantity,
        decimal? Cost,
        DateOnly OccurredOn,
        string SourceType,
        Guid? SourceId,
        Guid UserId,
        string? Reason = null,
        Guid? ReversesId = null);

    // cost = null means "valued at the current average" (waste, counts, adjustments).
    public InventoryMovement Record(Ingredient ingredient, Entry entry)
    {
        if (entry.Quantity == 0) throw new ArgumentException("A movement needs a quantity.", nameof(entry));

        var unitCost = entry.Cost ?? ingredient.AverageCost ?? 0m;
        var after = WeightedAverage.Apply(new WeightedAverage.Balance(ingredient.CurrentStock, ingredient.AverageCost),
            entry.Quantity, entry.Cost);
        ingredient.CurrentStock = after.Stock;
        ingredient.AverageCost = after.AverageCost;

        var movement = new InventoryMovement
        {
            IngredientId = ingredient.Id,
            OccurredOn = entry.OccurredOn,
            Type = entry.Type,
            Quantity = entry.Quantity,
            UnitCost = unitCost,
            TotalCost = Math.Round(entry.Quantity * unitCost, 2, MidpointRounding.AwayFromZero),
            SourceType = entry.SourceType,
            SourceId = entry.SourceId,
            ReversesId = entry.ReversesId,
            Reason = entry.Reason,
            CreatedById = entry.UserId,
            CreatedAt = clock.UtcNow,
        };
        db.InventoryMovements.Add(movement);
        return movement;
    }

    // Undoes a movement with the opposite quantity at its original cost. An exit taken when the ingredient had
    // no known average was valued at "no cost" (0): its reversal must not bring that 0 into the average, so it
    // is valued at the current average instead, as is any exit when there is still no average.
    public InventoryMovement Reverse(Ingredient ingredient, InventoryMovement original, Guid userId, string reason) =>
        Record(ingredient, new Entry(MovementType.Reversal, -original.Quantity,
            !MovementType.CarriesCost(original.Type) && (ingredient.AverageCost is null || original.UnitCost == 0) ? null : original.UnitCost,
            clock.Today, original.SourceType, original.SourceId, userId, reason, original.Id));

    // One serialization point for everything that depends on the opening count (the count itself and
    // purchase entries/reversals), held until the caller's transaction ends. Without it, a purchase saved
    // or cancelled while the opening count is being saved could miss its entry or keep a cancelled one.
    public const long OpeningLockKey = 727_001;

    public async Task LockOpeningAsync() =>
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({OpeningLockKey})");

    public Task<DateOnly?> OpeningDateAsync() =>
        db.StockCounts.Where(c => c.Type == StockCountType.Opening).Select(c => (DateOnly?)c.CountedOn).SingleOrDefaultAsync();
}
