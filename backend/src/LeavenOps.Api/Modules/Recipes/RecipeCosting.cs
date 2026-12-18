namespace LeavenOps.Api.Modules.Recipes;

// Direct ingredient cost of a recipe at the current weighted average of each ingredient (P4).
// When an ingredient has no known cost the totals are "incomplete": they only add the known lines.
public static class RecipeCosting
{
    public record Line(decimal BaseQuantity, decimal? UnitCost);

    // The weighted average; without one (no opening count yet, or an ingredient that does not keep
    // stock), the last purchase cost.
    public static decimal? UnitCostOf(LeavenOps.Api.Modules.Catalog.Ingredient ingredient) =>
        ingredient.AverageCost ?? ingredient.LastUnitCost;

    public record Result(decimal BatchCost, decimal PieceCost, bool IsComplete, decimal? Margin, decimal? WholesaleMargin);

    public static decimal? LineCost(Line line) =>
        line.UnitCost is { } cost ? Round(line.BaseQuantity * cost) : null;

    public static Result Calculate(IReadOnlyCollection<Line> lines, int yieldPieces, decimal price, decimal? wholesalePrice)
    {
        var batch = Round(lines.Sum(l => LineCost(l) ?? 0m));
        var piece = Round(batch / yieldPieces);
        var complete = lines.All(l => l.UnitCost is not null);
        // A margin over an incomplete cost would look better than it is, so it is not given.
        return new Result(batch, piece, complete,
            complete ? MarginOf(piece, price) : null,
            complete && wholesalePrice is { } w ? MarginOf(piece, w) : null);
    }

    // Share of the price left after the ingredients: (price − cost) ÷ price, as a fraction (0.7 = 70 %).
    private static decimal MarginOf(decimal pieceCost, decimal price) =>
        Math.Round((price - pieceCost) / price, 4, MidpointRounding.AwayFromZero);

    private static decimal Round(decimal value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
}
