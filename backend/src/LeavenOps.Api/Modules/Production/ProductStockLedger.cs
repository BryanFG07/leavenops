using LeavenOps.Api.Modules.Sales;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Production;

// The only place that writes product movements. Callers lock the products first (inside their
// transaction), then record; products.current_stock is updated on the same tracked rows, so it always
// equals the sum of movements.
public class ProductStockLedger(AppDbContext db, BusinessClock clock)
{
    public async Task<Dictionary<Guid, Product>> LockAsync(IEnumerable<Guid> productIds)
    {
        var ids = productIds.Distinct().Order().ToArray();
        if (ids.Length == 0) return [];
        await db.Database.ExecuteSqlAsync($"SELECT id FROM products WHERE id = ANY({ids}) ORDER BY id FOR UPDATE");
        var products = await db.Products.Where(p => ids.Contains(p.Id)).ToListAsync();
        // Rows this context already tracked may be older than the lock: re-read them.
        foreach (var product in products.Where(p => db.Entry(p).State == EntityState.Unchanged))
        {
            await db.Entry(product).ReloadAsync();
        }
        return products.ToDictionary(p => p.Id);
    }

    public ProductMovement Record(Product product, string type, int quantity, Guid userId, string? wasteReason = null,
        string? notes = null, decimal? unitPrice = null, Guid? saleId = null, Guid? reversesId = null,
        Guid? idempotencyKey = null, DateOnly? businessDate = null)
    {
        var movement = new ProductMovement
        {
            ProductId = product.Id,
            BusinessDate = businessDate ?? clock.Today,
            Type = type,
            Quantity = quantity,
            WasteReason = wasteReason,
            Notes = notes,
            UnitPrice = unitPrice,
            SaleId = saleId,
            ReversesId = reversesId,
            IdempotencyKey = idempotencyKey,
            CreatedById = userId,
            CreatedAt = clock.UtcNow,
        };
        product.CurrentStock += quantity;
        db.ProductMovements.Add(movement);
        return movement;
    }

    // Takes the pieces of every line whose product tracks stock. Never blocks: stock may go negative (P1, P5).
    // Call it BEFORE the sale is saved: it locks every product of the ticket in id order, so inserting the
    // sale items (whose foreign key share-locks their products) cannot deadlock with a production or a
    // reversal that already holds some of those products. EF inserts the sale before its movements.
    public async Task OnSaleAsync(Sale sale)
    {
        var byProduct = sale.Items.GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
        var products = await LockAsync(byProduct.Keys);
        foreach (var id in byProduct.Keys.Order())
        {
            if (!products.TryGetValue(id, out var product) || !product.TracksStock) continue;
            Record(product, ProductMovementType.Sale, -byProduct[id], sale.CreatedById, saleId: sale.Id, businessDate: sale.BusinessDate);
        }
    }

    // Returns exactly the pieces the sale took, on the day it is cancelled.
    public async Task OnSaleCancelledAsync(Guid saleId, Guid userId)
    {
        var taken = await db.ProductMovements.AsNoTracking()
            .Where(m => m.SaleId == saleId && m.Type == ProductMovementType.Sale)
            .GroupBy(m => m.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(m => m.Quantity) })
            .ToListAsync();
        if (taken.Count == 0) return;

        var products = await LockAsync(taken.Select(t => t.ProductId));
        foreach (var t in taken.OrderBy(t => t.ProductId))
        {
            Record(products[t.ProductId], ProductMovementType.SaleCancel, -t.Quantity, userId, saleId: saleId);
        }
    }
}
