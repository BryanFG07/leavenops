namespace LeavenOps.Api.Modules.Inventory;

// Weighted average cost. Pure, so the rules are easy to test:
// - A movement with its own cost (entry, or reversal of one) moves the average:
//     new_average = (stock x average + quantity x cost) / (stock + quantity)
// - Entering with no positive stock (or no known average) takes the entry cost.
// - Removing value never runs the formula on a zero or negative balance; the average is kept.
// - A movement without its own cost (waste, counts, adjustments) is valued at the current
//   average and never changes it.
public static class WeightedAverage
{
    public const int Decimals = 6;

    public record Balance(decimal Stock, decimal? AverageCost);

    public static Balance Apply(Balance before, decimal quantity, decimal? cost)
    {
        var stock = Round(before.Stock + quantity);
        if (cost is null) return new Balance(stock, before.AverageCost);

        decimal? average;
        if (quantity > 0)
        {
            average = before.Stock <= 0 || before.AverageCost is null
                ? cost
                : (before.Stock * before.AverageCost.Value + quantity * cost.Value) / stock;
        }
        else
        {
            average = stock > 0 && before.AverageCost is not null
                ? Math.Max(0m, (before.Stock * before.AverageCost.Value + quantity * cost.Value) / stock)
                : before.AverageCost;
        }

        return new Balance(stock, average is null ? null : Round(average.Value));
    }

    private static decimal Round(decimal value) => Math.Round(value, Decimals, MidpointRounding.AwayFromZero);
}
