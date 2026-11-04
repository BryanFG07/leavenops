using LeavenOps.Api.Modules.Purchasing;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Inventory;

// Purchases enter stock only after the opening count, and only when dated after it:
// purchases on or before the count date are already inside what was counted.
public class PurchaseInventory(AppDbContext db, InventoryLedger ledger) : IPurchaseInventory
{
    public Task LockAsync() => ledger.LockOpeningAsync();

    public async Task OnConfirmedAsync(Purchase purchase)
    {
        await ledger.LockOpeningAsync();
        var opening = await ledger.OpeningDateAsync();
        if (opening is null || purchase.PurchasedOn <= opening) return;

        var items = await db.PurchaseItems.Where(i => i.PurchaseId == purchase.Id).OrderBy(i => i.LineNumber).ToListAsync();
        await EnterAsync(items, purchase.PurchasedOn, purchase.CreatedById);
        await db.SaveChangesAsync();
    }

    public async Task OnCancelledAsync(Purchase purchase, Guid userId, string reason)
    {
        await ledger.LockOpeningAsync();
        var itemIds = purchase.Items.Select(i => i.Id).ToList();
        var entries = await db.InventoryMovements
            .Where(m => m.SourceType == MovementSource.PurchaseItem && m.Type == MovementType.Purchase && m.SourceId != null
                        && itemIds.Contains(m.SourceId.Value))
            .Where(m => !db.InventoryMovements.Any(r => r.ReversesId == m.Id))
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();
        if (entries.Count == 0) return;

        var ingredients = await ledger.LockAsync(entries.Select(m => m.IngredientId));
        foreach (var entry in entries)
        {
            ledger.Reverse(ingredients[entry.IngredientId], entry, userId, $"Compra {purchase.Folio} cancelada: {reason}");
        }
        await db.SaveChangesAsync();
    }

    // Entries for the given purchase lines, skipping non-stockable ingredients.
    // Shared by new purchases and by the opening count (purchases captured after its date).
    public async Task EnterAsync(IReadOnlyCollection<PurchaseItem> items, DateOnly purchasedOn, Guid userId)
    {
        var ingredients = await ledger.LockAsync(items.Select(i => i.IngredientId));
        foreach (var item in items)
        {
            var ingredient = ingredients[item.IngredientId];
            if (!ingredient.IsStockable) continue;

            ledger.Record(ingredient, new InventoryLedger.Entry(MovementType.Purchase, item.BaseQuantity, item.UnitCost, purchasedOn,
                MovementSource.PurchaseItem, item.Id, userId));
        }
    }
}
