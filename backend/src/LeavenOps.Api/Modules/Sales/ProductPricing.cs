using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace LeavenOps.Api.Modules.Sales;

// The only way prices change: the current value on the product plus a row in the history,
// so past sales (which copy the price charged) never change.
public static class ProductPricing
{
    public const decimal MaxPrice = 100_000m;

    public static void Set(AppDbContext db, Product product, string type, decimal? price, Guid userId, DateTime now)
    {
        if (type == PriceType.Retail)
        {
            product.CurrentPrice = price!.Value;
        }
        else
        {
            product.WholesalePrice = price;
        }

        db.Set<ProductPrice>().Add(new ProductPrice
        {
            ProductId = product.Id,
            PriceType = type,
            Price = price,
            EffectiveFrom = now,
            CreatedById = userId,
        });
    }

    // Validates a price for its type. Retail is required; wholesale may be null (no wholesale price).
    public static decimal? Validate(string field, string? type, decimal? price, ModelStateDictionary errors)
    {
        if (price is null)
        {
            if (type == PriceType.Retail) errors.AddModelError(field, "required");
            return null;
        }

        var rounded = Math.Round(price.Value, 2, MidpointRounding.AwayFromZero);
        if (rounded <= 0) errors.AddModelError(field, "must_be_positive");
        else if (rounded > MaxPrice) errors.AddModelError(field, "too_large");
        return rounded;
    }
}
