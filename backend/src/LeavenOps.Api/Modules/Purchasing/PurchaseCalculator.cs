namespace LeavenOps.Api.Modules.Purchasing;

// Pure purchase math. The ticket amount is the source of truth; quantities and costs derive from it:
//   base_quantity = package_count x package_size x factor(unit -> base unit)
//   unit_cost     = amount / base_quantity
//   package_price = amount / package_count
public static class PurchaseCalculator
{
    public const int MoneyDecimals = 2;
    public const int CostDecimals = 6;
    public const int QuantityDecimals = 6;

    public record Line(decimal Amount, decimal BaseQuantity, decimal UnitCost, decimal PackagePrice);

    public static Line CalculateLine(decimal packageCount, decimal packageSize, decimal factorToBase, decimal amount)
    {
        if (packageCount <= 0) throw new ArgumentOutOfRangeException(nameof(packageCount), "Must be positive.");
        if (packageSize <= 0) throw new ArgumentOutOfRangeException(nameof(packageSize), "Must be positive.");

        var roundedAmount = RoundMoney(amount);
        var baseQuantity = Math.Round(packageCount * packageSize * factorToBase, QuantityDecimals, MidpointRounding.AwayFromZero);
        if (baseQuantity <= 0) throw new ArgumentOutOfRangeException(nameof(packageCount), "Quantity rounds to zero.");

        return new Line(
            roundedAmount,
            baseQuantity,
            Math.Round(roundedAmount / baseQuantity, CostDecimals, MidpointRounding.AwayFromZero),
            Math.Round(roundedAmount / packageCount, CostDecimals, MidpointRounding.AwayFromZero));
    }

    public static decimal Total(IEnumerable<decimal> amounts) => RoundMoney(amounts.Sum());

    public static decimal RoundMoney(decimal value) => Math.Round(value, MoneyDecimals, MidpointRounding.AwayFromZero);

    // Relative change against the previous unit cost; null when there is no previous cost to compare.
    public static decimal? CostChange(decimal? previousUnitCost, decimal unitCost) =>
        previousUnitCost is > 0 ? (unitCost - previousUnitCost.Value) / previousUnitCost.Value : null;
}
