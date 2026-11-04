using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Purchasing;

public record PriceHistoryEntry(
    Guid PurchaseId,
    string Folio,
    DateOnly PurchasedOn,
    string SupplierName,
    string? Brand,
    string PackageName,
    decimal PackageSize,
    string UnitCode,
    bool IsBulk,
    decimal PackageCount,
    decimal Amount,
    decimal BaseQuantity,
    decimal UnitCost);

[ApiController]
[Route("api/ingredients/{id:guid}/price-history")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class PriceHistoryController(AppDbContext db) : ControllerBase
{
    // GET /api/ingredients/{id}/price-history
    // Every confirmed purchase line of the ingredient, newest first. Cancelled purchases are left out.
    [HttpGet]
    public async Task<ActionResult<List<PriceHistoryEntry>>> Index(Guid id)
    {
        if (!await db.Ingredients.AnyAsync(i => i.Id == id)) return NotFound();

        var rows = await db.PurchaseItems.AsNoTracking()
            .Where(i => i.IngredientId == id && i.Purchase.Status == PurchaseStatus.Confirmed)
            .OrderByDescending(i => i.Purchase.PurchasedOn)
            .ThenByDescending(i => i.Purchase.Number)
            .ThenByDescending(i => i.LineNumber)
            .Select(i => new
            {
                i.PurchaseId, i.Purchase.Number, i.Purchase.PurchasedOn, SupplierName = i.Purchase.Supplier.Name, i.Brand,
                i.PackageName, i.PackageSize, UnitCode = i.Unit.Code, i.IsBulk, i.PackageCount, i.Amount, i.BaseQuantity, i.UnitCost,
            })
            .ToListAsync();

        return rows.Select(r => new PriceHistoryEntry(r.PurchaseId, Purchase.FormatFolio(r.Number), r.PurchasedOn, r.SupplierName,
            r.Brand, r.PackageName, r.PackageSize, r.UnitCode, r.IsBulk, r.PackageCount, r.Amount, r.BaseQuantity, r.UnitCost)).ToList();
    }
}
