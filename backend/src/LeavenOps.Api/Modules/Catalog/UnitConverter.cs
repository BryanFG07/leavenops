namespace LeavenOps.Api.Modules.Catalog;

public static class UnitConverter
{
    public static bool AreCompatible(Unit from, Unit to) => from.Dimension == to.Dimension;

    // Factor that turns a quantity in `from` into the ingredient's base unit `to` (450 g -> kg = 0.001).
    public static decimal FactorTo(Unit from, Unit to)
    {
        if (!AreCompatible(from, to))
        {
            throw new InvalidOperationException($"Cannot convert {from.Code} to {to.Code}: different dimensions.");
        }
        return from.FactorToBase / to.FactorToBase;
    }
}
