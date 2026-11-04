using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Purchasing;

// Validates a purchase request and calculates every line. Shared by preview and save,
// so both always agree. Errors go to ModelState with keys like "items[0].amount".
public class PurchasePreparer(AppDbContext db, BusinessClock clock)
{
    public const int MaxItems = 100;
    public const string BulkPackageName = "A granel";
    public const decimal MaxAmount = 1_000_000m;
    public const decimal MaxQuantity = 100_000m;
    public const decimal MinBaseQuantity = 0.001m;

    private static decimal RoundQuantity(decimal value) =>
        Math.Round(value, PurchaseCalculator.QuantityDecimals, MidpointRounding.AwayFromZero);

    public record PreparedLine(
        int LineNumber,
        Ingredient Ingredient,
        Guid? PackageId,
        string? Brand,
        string PackageName,
        decimal PackageSize,
        Unit Unit,
        bool IsBulk,
        decimal PackageCount,
        PurchaseCalculator.Line Calculation);

    public record PreparedPurchase(
        Supplier Supplier,
        DateOnly PurchasedOn,
        string PaymentMethod,
        string? Notes,
        List<PreparedLine> Lines)
    {
        public decimal Total => PurchaseCalculator.Total(Lines.Select(l => l.Calculation.Amount));
    }

    public async Task<PreparedPurchase?> PrepareAsync(RecordPurchaseRequest request, ModelStateDictionary errors)
    {
        var today = clock.Today;
        if (request.PurchasedOn is null) errors.AddModelError("purchasedOn", "required");
        else if (request.PurchasedOn > today) errors.AddModelError("purchasedOn", "future_date");
        else if (request.PurchasedOn < today.AddYears(-1)) errors.AddModelError("purchasedOn", "too_old");

        if (!PaymentMethod.IsValid(request.PaymentMethod)) errors.AddModelError("paymentMethod", "invalid_payment_method");

        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (notes?.Length > Purchase.NotesMaxLength) errors.AddModelError("notes", "too_long");

        Supplier? supplier = null;
        if (request.SupplierId is null) errors.AddModelError("supplierId", "required");
        else
        {
            supplier = await db.Suppliers.SingleOrDefaultAsync(s => s.Id == request.SupplierId);
            if (supplier is null) errors.AddModelError("supplierId", "not_found");
            else if (!supplier.IsActive) errors.AddModelError("supplierId", "inactive");
        }

        var items = request.Items ?? [];
        if (items.Count == 0) errors.AddModelError("items", "required");
        else if (items.Count > MaxItems) errors.AddModelError("items", "too_many");

        var lines = new List<PreparedLine>();
        if (items.Count is > 0 and <= MaxItems)
        {
            var ingredientIds = items.Where(i => i.IngredientId is not null).Select(i => i.IngredientId!.Value).Distinct().ToList();
            var packageIds = items.Where(i => i.PackageId is not null).Select(i => i.PackageId!.Value).Distinct().ToList();
            var ingredients = await db.Ingredients.Include(i => i.BaseUnit).Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var packages = await db.Packages.Include(p => p.Unit).Where(p => packageIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
            var units = await db.Units.ToDictionaryAsync(u => u.Id);

            for (var index = 0; index < items.Count; index++)
            {
                var line = PrepareLine(index, items[index], ingredients, packages, units, errors);
                if (line is not null) lines.Add(line);
            }
        }

        return errors.IsValid ? new PreparedPurchase(supplier!, request.PurchasedOn!.Value, request.PaymentMethod!, notes, lines) : null;
    }

    private static PreparedLine? PrepareLine(
        int index,
        PurchaseLineRequest item,
        Dictionary<Guid, Ingredient> ingredients,
        Dictionary<Guid, Package> packages,
        Dictionary<Guid, Unit> units,
        ModelStateDictionary errors)
    {
        var prefix = $"items[{index}]";
        var valid = true;
        void Fail(string field, string code)
        {
            errors.AddModelError($"{prefix}.{field}", code);
            valid = false;
        }

        Ingredient? ingredient = null;
        if (item.IngredientId is null) Fail("ingredientId", "required");
        else if (!ingredients.TryGetValue(item.IngredientId.Value, out ingredient)) Fail("ingredientId", "not_found");
        else if (!ingredient.IsActive) Fail("ingredientId", "inactive");

        // A saved package fills whatever the line leaves empty.
        Package? package = null;
        if (item.PackageId is not null)
        {
            if (!packages.TryGetValue(item.PackageId.Value, out package)) Fail("packageId", "not_found");
            else if (ingredient is not null && package.IngredientId != ingredient.Id) Fail("packageId", "package_mismatch");
            else if (!package.IsActive) Fail("packageId", "inactive");
        }

        var isBulk = item.IsBulk ?? package?.IsBulk ?? false;
        var unitId = item.UnitId ?? package?.UnitId;
        var size = item.PackageSize ?? package?.Size ?? (isBulk ? 1m : null);
        var name = NameKey.Clean(item.PackageName ?? package?.Name);
        if (name.Length == 0 && isBulk) name = BulkPackageName;
        var brand = NameKey.Clean(item.Brand ?? package?.Brand);

        if (name.Length == 0) Fail("packageName", "required");
        else if (name.Length > PurchaseItem.TextMaxLength) Fail("packageName", "too_long");
        if (brand.Length > PurchaseItem.TextMaxLength) Fail("brand", "too_long");

        Unit? unit = null;
        if (unitId is null) Fail("unitId", "required");
        else if (!units.TryGetValue(unitId.Value, out unit)) Fail("unitId", "not_found");
        else if (ingredient is not null && !UnitConverter.AreCompatible(unit, ingredient.BaseUnit)) Fail("unitId", "incompatible_unit");

        // Quantities are stored with 6 decimals, so they are rounded before any check or math.
        size = size is null ? null : RoundQuantity(size.Value);
        var count = item.PackageCount is null ? (decimal?)null : RoundQuantity(item.PackageCount.Value);

        if (size is null) Fail("packageSize", "required");
        else if (size <= 0) Fail("packageSize", "must_be_positive");
        else if (size > MaxQuantity) Fail("packageSize", "too_large");

        if (count is null) Fail("packageCount", "required");
        else if (count <= 0) Fail("packageCount", "must_be_positive");
        else if (count > MaxQuantity) Fail("packageCount", "too_large");

        if (item.Amount is null) Fail("amount", "required");
        else if (item.Amount <= 0) Fail("amount", "must_be_positive");
        else if (item.Amount > MaxAmount) Fail("amount", "too_large");

        if (!valid) return null;

        // Below 1 g / 1 ml / 0.001 pieces the unit cost would overflow and is surely a typo.
        var factor = UnitConverter.FactorTo(unit!, ingredient!.BaseUnit);
        var baseQuantity = count!.Value * size!.Value * factor;
        if (baseQuantity < MinBaseQuantity)
        {
            Fail("packageCount", "too_small");
            return null;
        }
        if (baseQuantity > MaxQuantity)
        {
            Fail("packageCount", "too_large");
            return null;
        }

        var calculation = PurchaseCalculator.CalculateLine(count.Value, size.Value, factor, item.Amount!.Value);
        return new PreparedLine(index + 1, ingredient, package?.Id, brand.Length == 0 ? null : brand, name, size.Value, unit!, isBulk,
            count.Value, calculation);
    }
}
